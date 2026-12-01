using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Audit;
using MoGuard.Api.Common.Auth;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Protection;
using MoGuard.Api.Common.Time;

namespace MoGuard.Api.Features.Protection;

public record EnableInput(long ThresholdUnusual, long ThresholdGuardian, int WaitMinutes, long? UsualAmountAnswer, bool Acknowledged = false);
public record PatchInput(long? ThresholdUnusual, long? ThresholdGuardian, int? WaitMinutes);
public record ChangeDecisionInput([RegularExpression("^(APPROVE|REJECT)$", ErrorMessage = "decision chỉ nhận APPROVE hoặc REJECT.")] string Decision);

[ApiController]
[Authorize]
public class ProtectionController(AppDbContext db, ProtectionService protection, IClock clock) : ControllerBase
{
    static readonly int[] WaitOptions = [30, 60, 120]; // BR-11

    // API Contract 3.10. pendingChangeRequest stays null until Phase 7 adds reduction requests.
    [HttpGet("/v1/protection")]
    public async Task<IActionResult> Get(CancellationToken ct) => Ok(await View(User.CurrentUserId(), ct));

    [HttpGet("/v1/protection/suggestion")]
    public async Task<IActionResult> Suggestion([Range(1, long.MaxValue)] long? usualAmount, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        if (await protection.SuggestAsync(me, usualAmount, ct) is { } s)
            return Ok(new { s.ThresholdUnusual, s.ThresholdGuardian, s.Source, s.BasedOnTransactions });
        // Engine unavailable: keep the current thresholds (API Contract 1.2).
        var cur = await db.ProtectionSettings.FirstAsync(p => p.UserId == me, ct);
        return Ok(new { cur.ThresholdUnusual, cur.ThresholdGuardian, Source = cur.ThresholdSource, BasedOnTransactions = (int?)null });
    }

    // First setup (BR-25): thresholds and wait are free. After PAUSED (BR-21) the same call turns it back on with the settings kept.
    [HttpPost("/v1/protection/enable")]
    public async Task<IActionResult> Enable(EnableInput req, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        Check(req.ThresholdUnusual > 0 && req.ThresholdUnusual < req.ThresholdGuardian, "thresholdUnusual phải lớn hơn 0 và nhỏ hơn thresholdGuardian.");
        Check(WaitOptions.Contains(req.WaitMinutes), "waitMinutes chỉ nhận 30, 60 hoặc 120.");
        Check(req.UsualAmountAnswer is null or > 0, "usualAmountAnswer phải lớn hơn 0.");
        Check(req.Acknowledged, "Bạn cần đồng ý với khoảng chờ, tạm giữ và trách nhiệm của mình (acknowledged phải là true)."); // FR-SAFE-01, BR-41
        if (!await db.GuardianLinks.AnyAsync(l => l.ProtectedUserId == me && l.Status == "ACTIVE", ct))
            throw new ApiException("SAFE_MODE_REQUIRES_GUARDIAN", 422, "Bạn cần ít nhất 1 người thân đã chấp nhận trước khi bật Chuyển tiền an toàn.");

        var s = await db.ProtectionSettings.FirstAsync(p => p.UserId == me, ct);
        if (s.InitialSetupDone)
        {
            s.Resume(clock.UtcNow);
            db.Log(me, "SAFE_MODE_RESUMED", "PROTECTION", me);
        }
        else
        {
            var suggested = await protection.SuggestAsync(me, req.UsualAmountAnswer, ct);
            var matches = suggested is not null
                ? suggested.ThresholdUnusual == req.ThresholdUnusual && suggested.ThresholdGuardian == req.ThresholdGuardian
                : s.ThresholdUnusual == req.ThresholdUnusual && s.ThresholdGuardian == req.ThresholdGuardian;
            var source = matches ? suggested?.Source ?? s.ThresholdSource : "USER";
            s.Enable(req.ThresholdUnusual, req.ThresholdGuardian, req.WaitMinutes, req.UsualAmountAnswer, source, clock.UtcNow);
            db.ThresholdHistory.Add(new ThresholdHistory
            {
                UserId = me, ThresholdUnusual = req.ThresholdUnusual, ThresholdGuardian = req.ThresholdGuardian,
                Source = source switch { "AI" => "SETUP_AI", "DEFAULT" => "DEFAULT", _ => "SETUP_USER" },
            });
            db.Log(me, "SAFE_MODE_ENABLED", "PROTECTION", me, new { req.ThresholdUnusual, req.ThresholdGuardian, req.WaitMinutes, source });
        }
        await db.SaveChangesAsync(ct);
        return Ok(await View(me, ct));
    }

    // BR-22: raising protection applies at once. BR-19: lowering it becomes one request for the guardians; the old setting stays until then.
    // A request that mixes both applies the raising part now and sends the lowering part. Nothing changes if a request is already pending.
    [HttpPatch("/v1/protection")]
    public async Task<IActionResult> Patch(PatchInput req, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        Check(req.ThresholdUnusual is not null || req.ThresholdGuardian is not null || req.WaitMinutes is not null, "Cần gửi ít nhất một trường cần đổi.");
        await using var dbTx = await db.LockUserAsync(me, ct);
        var s = await db.ProtectionSettings.FirstAsync(p => p.UserId == me, ct);
        var unusual = req.ThresholdUnusual ?? s.ThresholdUnusual ?? 0;
        var guardian = req.ThresholdGuardian ?? s.ThresholdGuardian ?? 0;
        Check(unusual > 0 && unusual < guardian, "thresholdUnusual phải lớn hơn 0 và nhỏ hơn thresholdGuardian.");
        Check(req.WaitMinutes is null || WaitOptions.Contains(req.WaitMinutes.Value), "waitMinutes chỉ nhận 30, 60 hoặc 120.");

        long? raiseUnusual = req.ThresholdUnusual > s.ThresholdUnusual ? req.ThresholdUnusual : null;
        long? raiseGuardian = req.ThresholdGuardian > s.ThresholdGuardian ? req.ThresholdGuardian : null;
        int? shorter = req.WaitMinutes < s.WaitMinutes ? req.WaitMinutes : null;
        var lowering = raiseUnusual is not null || raiseGuardian is not null || shorter is not null;

        ProtectionChangeRequest? change = null;
        if (lowering)
        {
            if (s.SafeMode != "ON" || !s.InitialSetupDone)
                throw new ApiException("INVALID_STATE", 409, "Chế độ an toàn chưa bật nên chưa có gì để giảm.", new { currentStatus = s.SafeMode });
            if (!await db.GuardianLinks.AnyAsync(l => l.ProtectedUserId == me && l.Status == "ACTIVE", ct))
                throw new ApiException("INVALID_STATE", 409, "Không còn người thân đang hoạt động để duyệt thay đổi này.");
            change = await db.OpenChangeRequestAsync(me, raiseUnusual is not null || raiseGuardian is not null ? "RAISE_THRESHOLD" : "SHORTEN_WAIT",
                new ChangeRequests.Payload(raiseUnusual, raiseGuardian, shorter), clock.UtcNow, ct);
        }

        var applied = new Dictionary<string, object>();
        if (req.ThresholdUnusual < s.ThresholdUnusual) applied["thresholdUnusual"] = req.ThresholdUnusual.Value;
        if (req.ThresholdGuardian < s.ThresholdGuardian) applied["thresholdGuardian"] = req.ThresholdGuardian.Value;
        if (req.WaitMinutes > s.WaitMinutes) applied["waitMinutes"] = req.WaitMinutes.Value;
        if (applied.Count > 0)
        {
            s.Tighten(req.ThresholdUnusual < s.ThresholdUnusual ? req.ThresholdUnusual : null, req.ThresholdGuardian < s.ThresholdGuardian ? req.ThresholdGuardian : null,
                req.WaitMinutes > s.WaitMinutes ? req.WaitMinutes : null, clock.UtcNow);
            if (applied.ContainsKey("thresholdUnusual") || applied.ContainsKey("thresholdGuardian"))
                db.ThresholdHistory.Add(new ThresholdHistory { UserId = me, ThresholdUnusual = s.ThresholdUnusual!.Value, ThresholdGuardian = s.ThresholdGuardian!.Value, Source = "USER_DECREASE" });
            db.Log(me, "PROTECTION_TIGHTENED", "PROTECTION", me, applied);
        }
        await db.SaveChangesAsync(ct);
        if (dbTx is not null) await dbTx.CommitAsync(ct);
        return Ok(new { applied, changeRequest = change is null ? null : ChangeRequests.CreatedView(change) });
    }

    // BR-19: turning the safe mode off is a request to the guardians, like any other lowering.
    [HttpPost("/v1/protection/disable")]
    public async Task<IActionResult> Disable(CancellationToken ct)
    {
        var me = User.CurrentUserId();
        await using var dbTx = await db.LockUserAsync(me, ct);
        var s = await db.ProtectionSettings.FirstAsync(p => p.UserId == me, ct);
        if (s.SafeMode != "ON")
            throw new ApiException("INVALID_STATE", 409, "Chế độ an toàn đang không bật.", new { currentStatus = s.SafeMode });
        var change = await db.OpenChangeRequestAsync(me, "DISABLE_SAFE_MODE", new ChangeRequests.Payload(), clock.UtcNow, ct);
        await db.SaveChangesAsync(ct);
        if (dbTx is not null) await dbTx.CommitAsync(ct);
        return Ok(new { changeRequest = ChangeRequests.CreatedView(change) });
    }

    [HttpGet("/v1/protection/change-requests/{id:guid}")]
    public async Task<IActionResult> GetChange(Guid id, CancellationToken ct)
    {
        await ChangeRequests.SweepChangeRequestsAsync(db, clock.UtcNow, null, ct); // so a request past its 48 hours never shows as pending
        db.ChangeTracker.Clear();
        return Ok(await db.DetailViewAsync(await FindChange(id, ct), User.CurrentUserId(), ct));
    }

    // The owner takes the request back; the old settings were never changed (BR-19).
    [HttpPost("/v1/protection/change-requests/{id:guid}/withdraw")]
    public async Task<IActionResult> Withdraw(Guid id, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        await using var dbTx = await db.LockUserAsync(me, ct);
        var r = await FindChange(id, ct);
        if (r.UserId != me) throw new ApiException("FORBIDDEN", 403, "Chỉ người gửi yêu cầu mới rút lại được.");
        r.Withdraw();
        db.Log(me, "CHANGE_WITHDRAWN", "CHANGE_REQUEST", r.Id);
        await db.SaveChangesAsync(ct);
        if (dbTx is not null) await dbTx.CommitAsync(ct);
        return Ok(new { requestId = r.Id, status = r.Status });
    }

    // BR-19, BR-20: any eligible guardian decides; the first answer wins, the second finds the request decided.
    [HttpPost("/v1/protection/change-requests/{id:guid}/decision")]
    public async Task<IActionResult> Decide(Guid id, ChangeDecisionInput req, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        var owner = (await FindChange(id, ct)).UserId;
        await using var dbTx = await db.LockUserAsync(owner, ct);
        await ChangeRequests.SweepChangeRequestsAsync(db, clock.UtcNow, owner, ct);
        db.ChangeTracker.Clear();
        var r = await FindChange(id, ct);
        if (!(await db.ApproversAsync(r, ct)).Contains(me))
            throw new ApiException("FORBIDDEN", 403, "Bạn không phải người thân được quyền xử lý yêu cầu này.");
        r.EnsurePending();
        if (req.Decision == "APPROVE") await db.ApplyChangeRequestAsync(r, "GUARDIAN_APPROVAL", me, clock.UtcNow, ct);
        else
        {
            r.Reject(me, clock.UtcNow);
            db.Log(me, "CHANGE_REJECTED", "CHANGE_REQUEST", r.Id);
        }
        await db.SaveChangesAsync(ct);
        if (dbTx is not null) await dbTx.CommitAsync(ct);
        return Ok(new { requestId = r.Id, status = r.Status });
    }

    async Task<ProtectionChangeRequest> FindChange(Guid id, CancellationToken ct) =>
        await db.ProtectionChangeRequests.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new ApiException("NOT_FOUND", 404, "Không tìm thấy yêu cầu.");

    async Task<object> View(Guid userId, CancellationToken ct)
    {
        await ChangeRequests.SweepChangeRequestsAsync(db, clock.UtcNow, userId, ct);
        db.ChangeTracker.Clear();
        var s = await db.ProtectionSettings.FirstAsync(p => p.UserId == userId, ct);
        return new
        {
            s.SafeMode, s.WaitMinutes, s.ThresholdUnusual, s.ThresholdGuardian, s.ThresholdSource, s.InitialSetupDone,
            ActiveGuardianCount = await db.GuardianLinks.CountAsync(l => l.ProtectedUserId == userId && l.Status == "ACTIVE", ct),
            PendingChangeRequest = await db.PendingViewAsync(userId, ct),
        };
    }

    static void Check(bool ok, string message)
    {
        if (!ok) throw new ApiException("VALIDATION_ERROR", 400, message);
    }
}
