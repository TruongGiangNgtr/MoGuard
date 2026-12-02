using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Audit;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Notifications;
using MoGuard.Api.Common.Persistence;

namespace MoGuard.Api.Common.Protection;

// Requests to lower protection (BR-19, BR-20). Shared by the protection endpoints, the removal request and the timer, so none calls another feature.
// Only timestamps in the database decide when a request applies by itself, so a restart loses nothing.
public static class ChangeRequests
{
    public static readonly TimeSpan AutoApplyAfter = TimeSpan.FromHours(48);

    public record Payload(long? ThresholdUnusual = null, long? ThresholdGuardian = null, int? WaitMinutes = null, string? GuardianName = null, Guid? LinkId = null);

    public static Payload ReadPayload(this ProtectionChangeRequest r) => JsonSerializer.Deserialize<Payload>(r.Payload, JsonSerializerOptions.Web)!;

    // Everyone who may answer: all ACTIVE guardians, except the one being removed (BR-20).
    public static async Task<List<Guid>> ApproversAsync(this AppDbContext db, ProtectionChangeRequest r, CancellationToken ct)
    {
        var removed = r.ChangeType == "REMOVE_GUARDIAN" ? r.ReadPayload().LinkId : null;
        return await db.GuardianLinks.Where(l => l.ProtectedUserId == r.UserId && l.Status == "ACTIVE" && l.Id != removed)
            .Select(l => l.GuardianUserId).ToListAsync(ct);
    }

    // BR-19: one pending request per user. The caller has checked there is somebody who can answer.
    public static async Task<ProtectionChangeRequest> OpenChangeRequestAsync(this AppDbContext db, Guid userId, string changeType, Payload payload,
        DateTimeOffset now, CancellationToken ct)
    {
        if (await db.ProtectionChangeRequests.AnyAsync(r => r.UserId == userId && r.Status == "PENDING", ct))
            throw new ApiException("CHANGE_REQUEST_PENDING_EXISTS", 409, "Bạn đang có một yêu cầu giảm bảo vệ chờ người thân xử lý.");
        var req = new ProtectionChangeRequest
        {
            UserId = userId, ChangeType = changeType, Payload = JsonSerializer.Serialize(payload, JsonSerializerOptions.Web), AutoApplyAt = now + AutoApplyAfter,
        };
        db.ProtectionChangeRequests.Add(req);
        var name = await db.Users.Where(u => u.Id == userId).Select(u => u.FullName).FirstAsync(ct);
        foreach (var g in await db.ApproversAsync(req, ct))
            db.Notify(g, "N10", new { requestId = req.Id, protectedName = name, changeType, autoApplyAt = req.AutoApplyAt }, "CHANGE_REQUEST", req.Id);
        db.Log(userId, "CHANGE_REQUESTED", "CHANGE_REQUEST", req.Id, new { changeType });
        return req;
    }

    // Applies the request and tells the guardians (N16). via is GUARDIAN_APPROVAL or TIMEOUT.
    public static async Task ApplyChangeRequestAsync(this AppDbContext db, ProtectionChangeRequest r, string via, Guid? decidedBy, DateTimeOffset now, CancellationToken ct)
    {
        r.EnsurePending(); // before any change to the settings
        var p = r.ReadPayload();
        var s = await db.ProtectionSettings.FirstAsync(x => x.UserId == r.UserId, ct);
        var approvers = await db.ApproversAsync(r, ct);
        if (s.SafeMode != "ON" && r.ChangeType != "REMOVE_GUARDIAN")
        {
            r.Withdraw(); // the safe mode is no longer on, so there is nothing left to lower
            return;
        }
        switch (r.ChangeType)
        {
            case "DISABLE_SAFE_MODE":
                s.Disable(now);
                if (p.LinkId is { } last && await db.GuardianLinks.FirstOrDefaultAsync(l => l.Id == last && l.Status == "ACTIVE", ct) is { } lastLink) lastLink.Remove(now); // BR-20: the last guardian is removed with it
                break;
            case "RAISE_THRESHOLD" or "SHORTEN_WAIT":
                s.Loosen(p.ThresholdUnusual, p.ThresholdGuardian, p.WaitMinutes, now);
                if (p.ThresholdUnusual is not null || p.ThresholdGuardian is not null)
                    db.ThresholdHistory.Add(new ThresholdHistory
                    {
                        UserId = r.UserId, ThresholdUnusual = s.ThresholdUnusual!.Value, ThresholdGuardian = s.ThresholdGuardian!.Value, Source = "CHANGE_REQUEST",
                    });
                break;
            case "REMOVE_GUARDIAN":
                if (await db.GuardianLinks.FirstOrDefaultAsync(l => l.Id == p.LinkId && l.Status == "ACTIVE", ct) is { } link) link.Remove(now);
                break;
        }
        r.Apply(via, decidedBy, now);
        var name = await db.Users.Where(u => u.Id == r.UserId).Select(u => u.FullName).FirstAsync(ct);
        foreach (var g in approvers)
            db.Notify(g, "N16", new { protectedName = name, changeType = r.ChangeType, reason = via == "TIMEOUT" ? "TIMEOUT" : "GUARDIAN" }, "CHANGE_REQUEST", r.Id);
        db.Notify(r.UserId, "N16", new { protectedName = name, changeType = r.ChangeType, reason = via == "TIMEOUT" ? "TIMEOUT" : "GUARDIAN", self = true }, "CHANGE_REQUEST", r.Id); // Overview section 10: user and guardians
        db.Log(decidedBy ?? r.UserId, "CHANGE_APPLIED", "CHANGE_REQUEST", r.Id, new { r.ChangeType, via });
    }

    // BR-19: nobody answered within 48 hours, so it applies. Each user is handled under the same lock as money movement and decisions.
    public static async Task SweepChangeRequestsAsync(AppDbContext db, DateTimeOffset now, Guid? onlyUserId, CancellationToken ct)
    {
        var users = await db.ProtectionChangeRequests.Where(r => r.Status == "PENDING" && r.AutoApplyAt <= now && (onlyUserId == null || r.UserId == onlyUserId))
            .Select(r => r.UserId).Distinct().ToListAsync(ct);
        foreach (var userId in users)
        {
            db.ChangeTracker.Clear();
            await using var dbTx = await db.LockUserAsync(userId, ct);
            var r = await db.ProtectionChangeRequests.FirstOrDefaultAsync(x => x.UserId == userId && x.Status == "PENDING" && x.AutoApplyAt <= now, ct);
            if (r is null) continue;
            await db.ApplyChangeRequestAsync(r, "TIMEOUT", null, now, ct);
            await db.SaveChangesAsync(ct);
            if (dbTx is not null) await dbTx.CommitAsync(ct);
        }
    }

    public static async Task<object?> PendingViewAsync(this AppDbContext db, Guid userId, CancellationToken ct)
    {
        var r = await db.ProtectionChangeRequests.FirstOrDefaultAsync(x => x.UserId == userId && x.Status == "PENDING", ct);
        return r is null ? null : new { requestId = r.Id, changeType = r.ChangeType, status = r.Status, autoApplyAt = r.AutoApplyAt, payload = r.ReadPayload() };
    }

    // Detail for the owner and for the guardians who may answer (nobody else, NOT_FOUND).
    public static async Task<object> DetailViewAsync(this AppDbContext db, ProtectionChangeRequest r, Guid me, CancellationToken ct)
    {
        var approvers = await db.ApproversAsync(r, ct);
        if (r.UserId != me && !approvers.Contains(me)) throw new ApiException("NOT_FOUND", 404, "Không tìm thấy yêu cầu.");
        var owner = await db.Users.Where(u => u.Id == r.UserId).Select(u => new { id = u.Id, name = u.FullName }).FirstAsync(ct);
        var decidedBy = r.DecidedBy is { } d ? await db.Users.Where(u => u.Id == d).Select(u => u.FullName).FirstOrDefaultAsync(ct) : null;
        return new
        {
            requestId = r.Id, changeType = r.ChangeType, status = r.Status, autoApplyAt = r.AutoApplyAt, appliedVia = r.AppliedVia,
            protectedUser = owner, payload = r.ReadPayload(), canDecide = r.Status == "PENDING" && approvers.Contains(me), decidedByName = decidedBy,
        };
    }

    public static object CreatedView(ProtectionChangeRequest r) =>
        new { requestId = r.Id, changeType = r.ChangeType, status = r.Status, autoApplyAt = r.AutoApplyAt };
}
