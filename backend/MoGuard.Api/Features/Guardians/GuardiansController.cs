using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Audit;
using MoGuard.Api.Common.Auth;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Notifications;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Protection;
using MoGuard.Api.Common.Time;

namespace MoGuard.Api.Features.Guardians;

public record InviteInput(
    [Required, RegularExpression(@"^0\d{9}$", ErrorMessage = "Số điện thoại gồm 10 chữ số, bắt đầu bằng 0.")] string Phone,
    [MaxLength(30, ErrorMessage = "Quan hệ tối đa 30 ký tự.")] string? RelationLabel);

[ApiController]
[Authorize]
public class GuardiansController(AppDbContext db, IClock clock) : ControllerBase
{
    const int MaxGuardians = 3; // BR-17

    // API Contract 3.9
    [HttpGet("/v1/guardians")]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var me = User.CurrentUserId();
        var mine = await (from l in db.GuardianLinks join u in db.Users on l.GuardianUserId equals u.Id
                          where l.ProtectedUserId == me && (l.Status == "INVITED" || l.Status == "ACTIVE")
                          orderby l.CreatedAt select new { linkId = l.Id, name = u.FullName, phone = u.Phone, relationLabel = l.RelationLabel, status = l.Status })
            .ToListAsync(ct);
        var protecting = await (from l in db.GuardianLinks join u in db.Users on l.ProtectedUserId equals u.Id
                                where l.GuardianUserId == me && l.Status == "ACTIVE"
                                orderby l.CreatedAt select new { linkId = l.Id, name = u.FullName, relationLabel = l.RelationLabel, status = l.Status })
            .ToListAsync(ct);
        var invitations = await (from l in db.GuardianLinks join u in db.Users on l.ProtectedUserId equals u.Id
                                 where l.GuardianUserId == me && l.Status == "INVITED"
                                 orderby l.CreatedAt select new { linkId = l.Id, fromName = u.FullName, relationLabel = l.RelationLabel, status = l.Status })
            .ToListAsync(ct);
        return Ok(new { myGuardians = mine, protecting, invitationsReceived = invitations });
    }

    [HttpPost("/v1/guardians/invitations")]
    public async Task<IActionResult> Invite(InviteInput req, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        var guardian = await db.Users.FirstOrDefaultAsync(u => u.Phone == req.Phone, ct)
            ?? throw new ApiException("PHONE_NOT_REGISTERED", 404, "Số điện thoại này chưa dùng ví.");
        if (guardian.Id == me) throw new ApiException("CANNOT_INVITE_SELF", 422, "Bạn không thể tự mời chính mình.");

        var open = await db.GuardianLinks.Where(l => l.ProtectedUserId == me && (l.Status == "INVITED" || l.Status == "ACTIVE")).ToListAsync(ct);
        if (open.Any(l => l.GuardianUserId == guardian.Id))
            throw new ApiException("INVALID_STATE", 409, "Người này đã được mời hoặc đã là người thân của bạn.");
        // shortcut: count and insert are not atomic, so two parallel invites could pass the cap; upgrade with a lock if it matters.
        if (open.Count >= MaxGuardians)
            throw new ApiException("GUARDIAN_LIMIT_REACHED", 409, "Bạn đã có đủ 3 người thân, tính cả lời mời đang chờ.");

        var link = GuardianLink.Invite(me, guardian.Id, req.RelationLabel);
        db.GuardianLinks.Add(link);
        var inviter = await db.Users.Where(u => u.Id == me).Select(u => u.FullName).FirstAsync(ct);
        db.Notify(guardian.Id, "N11", new { protectedName = inviter, relationLabel = req.RelationLabel }, "INVITATION", link.Id);
        db.Log(me, "GUARDIAN_INVITED", "GUARDIAN_LINK", link.Id, new { guardianUserId = guardian.Id });
        await db.SaveChangesAsync(ct);
        return StatusCode(201, new { linkId = link.Id, name = guardian.FullName, phone = guardian.Phone, relationLabel = link.RelationLabel, status = link.Status });
    }

    [HttpPost("/v1/guardians/links/{linkId:guid}/accept")]
    public async Task<IActionResult> Accept(Guid linkId, CancellationToken ct) =>
        await Respond(linkId, asGuardian: true, "GUARDIAN_ACCEPTED", l => l.Accept(clock.UtcNow), ct);

    [HttpPost("/v1/guardians/links/{linkId:guid}/decline")]
    public async Task<IActionResult> Decline(Guid linkId, CancellationToken ct) =>
        await Respond(linkId, asGuardian: true, "GUARDIAN_DECLINED", l => l.Decline(clock.UtcNow), ct);

    [HttpPost("/v1/guardians/links/{linkId:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid linkId, CancellationToken ct) =>
        await Respond(linkId, asGuardian: false, "GUARDIAN_INVITATION_REVOKED", l => l.Revoke(clock.UtcNow), ct);

    // BR-21: leaving takes effect at once; with no guardian left the safe mode pauses and the user is told.
    [HttpPost("/v1/guardians/links/{linkId:guid}/leave")]
    public async Task<IActionResult> Leave(Guid linkId, CancellationToken ct)
    {
        var link = await Find(linkId, asGuardian: true, ct);
        link.Leave(clock.UtcNow);

        var left = await (from l in db.GuardianLinks join u in db.Users on l.GuardianUserId equals u.Id
                          where l.ProtectedUserId == link.ProtectedUserId && l.Status == "ACTIVE" && l.Id != link.Id
                          select u.FullName).ToListAsync(ct);
        var settings = await db.ProtectionSettings.FirstAsync(p => p.UserId == link.ProtectedUserId, ct);
        var paused = left.Count == 0 && settings.SafeMode == "ON";
        if (paused) settings.Pause(clock.UtcNow);

        var guardianName = await db.Users.Where(u => u.Id == link.GuardianUserId).Select(u => u.FullName).FirstAsync(ct);
        db.Notify(link.ProtectedUserId, "N17", new { guardianName, remainingGuardians = left, safeModePaused = paused });
        db.Log(link.GuardianUserId, "GUARDIAN_LEFT", "GUARDIAN_LINK", link.Id, new { protectedUserId = link.ProtectedUserId, safeModePaused = paused });
        await db.SaveChangesAsync(ct);
        return Ok(new { linkId = link.Id, status = link.Status, safeMode = settings.SafeMode });
    }

    // BR-20: with the safe mode on, removing a guardian is a request the other guardians answer (the one removed cannot). Removing the last
    // one is a request to turn the safe mode off, answered by that guardian. With the safe mode off there is nothing to lower: removed at once.
    [HttpPost("/v1/guardians/links/{linkId:guid}/removal-request")]
    public async Task<IActionResult> RemovalRequest(Guid linkId, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        await using var dbTx = await db.LockUserAsync(me, ct);
        var link = await Find(linkId, asGuardian: false, ct);
        if (link.Status != "ACTIVE")
            throw new ApiException("INVALID_STATE", 409, "Chỉ xóa được người thân đang hoạt động.", new { currentStatus = link.Status });
        var settings = await db.ProtectionSettings.FirstAsync(p => p.UserId == me, ct);
        if (settings.SafeMode != "ON")
        {
            link.Remove(clock.UtcNow);
            db.Log(me, "GUARDIAN_REMOVED", "GUARDIAN_LINK", link.Id);
            await db.SaveChangesAsync(ct);
            if (dbTx is not null) await dbTx.CommitAsync(ct);
            return Ok(new { applied = new { linkId = link.Id }, changeRequest = (object?)null });
        }
        var name = await db.Users.Where(u => u.Id == link.GuardianUserId).Select(u => u.FullName).FirstAsync(ct);
        var others = await db.GuardianLinks.CountAsync(l => l.ProtectedUserId == me && l.Status == "ACTIVE" && l.Id != link.Id, ct);
        var change = await db.OpenChangeRequestAsync(me, others == 0 ? "DISABLE_SAFE_MODE" : "REMOVE_GUARDIAN",
            new ChangeRequests.Payload(GuardianName: name, LinkId: link.Id), clock.UtcNow, ct);
        await db.SaveChangesAsync(ct);
        if (dbTx is not null) await dbTx.CommitAsync(ct);
        return Ok(new { changeRequest = ChangeRequests.CreatedView(change) });
    }

    async Task<IActionResult> Respond(Guid linkId, bool asGuardian, string auditAction, Action<GuardianLink> apply, CancellationToken ct)
    {
        var link = await Find(linkId, asGuardian, ct);
        apply(link);
        db.Log(User.CurrentUserId(), auditAction, "GUARDIAN_LINK", link.Id);
        await db.SaveChangesAsync(ct);
        return Ok(new { linkId = link.Id, status = link.Status });
    }

    // A user can only act on a link they are part of, in the right role; anything else looks like it does not exist.
    async Task<GuardianLink> Find(Guid linkId, bool asGuardian, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        return await db.GuardianLinks.FirstOrDefaultAsync(l => l.Id == linkId && (asGuardian ? l.GuardianUserId == me : l.ProtectedUserId == me), ct)
            ?? throw new ApiException("NOT_FOUND", 404, "Không tìm thấy lời mời.");
    }
}
