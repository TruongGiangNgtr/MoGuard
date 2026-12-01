using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Audit;
using MoGuard.Api.Common.Auth;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Time;

namespace MoGuard.Api.Features.Protection;

public record EnableInput(long ThresholdUnusual, long ThresholdGuardian, int WaitMinutes, long? UsualAmountAnswer, bool Acknowledged = false);
public record PatchInput(long? ThresholdUnusual, long? ThresholdGuardian, int? WaitMinutes);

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

    // Raising protection applies at once (BR-22). Lowering it needs the guardians' approval (BR-19): that request is Phase 7,
    // so for now a request with any lowering field is refused whole and nothing is changed.
    [HttpPatch("/v1/protection")]
    public async Task<IActionResult> Patch(PatchInput req, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        Check(req.ThresholdUnusual is not null || req.ThresholdGuardian is not null || req.WaitMinutes is not null, "Cần gửi ít nhất một trường cần đổi.");
        var s = await db.ProtectionSettings.FirstAsync(p => p.UserId == me, ct);
        var unusual = req.ThresholdUnusual ?? s.ThresholdUnusual ?? 0;
        var guardian = req.ThresholdGuardian ?? s.ThresholdGuardian ?? 0;
        Check(unusual > 0 && unusual < guardian, "thresholdUnusual phải lớn hơn 0 và nhỏ hơn thresholdGuardian.");
        Check(req.WaitMinutes is null || WaitOptions.Contains(req.WaitMinutes.Value), "waitMinutes chỉ nhận 30, 60 hoặc 120.");

        var lowering = new List<string>();
        if (req.ThresholdUnusual > s.ThresholdUnusual) lowering.Add("thresholdUnusual");
        if (req.ThresholdGuardian > s.ThresholdGuardian) lowering.Add("thresholdGuardian");
        if (req.WaitMinutes < s.WaitMinutes) lowering.Add("waitMinutes");
        if (lowering.Count > 0)
            throw new ApiException("VALIDATION_ERROR", 400, "Thay đổi này làm giảm bảo vệ nên cần người thân đồng ý; tính năng này chưa có.", new { reducingFields = lowering });

        var applied = new Dictionary<string, object>();
        if (req.ThresholdUnusual < s.ThresholdUnusual) applied["thresholdUnusual"] = req.ThresholdUnusual.Value;
        if (req.ThresholdGuardian < s.ThresholdGuardian) applied["thresholdGuardian"] = req.ThresholdGuardian.Value;
        if (req.WaitMinutes > s.WaitMinutes) applied["waitMinutes"] = req.WaitMinutes.Value;
        if (applied.Count > 0)
        {
            s.Tighten(req.ThresholdUnusual, req.ThresholdGuardian, req.WaitMinutes, clock.UtcNow);
            if (applied.ContainsKey("thresholdUnusual") || applied.ContainsKey("thresholdGuardian"))
                db.ThresholdHistory.Add(new ThresholdHistory { UserId = me, ThresholdUnusual = unusual, ThresholdGuardian = guardian, Source = "USER_DECREASE" });
            db.Log(me, "PROTECTION_TIGHTENED", "PROTECTION", me, applied);
            await db.SaveChangesAsync(ct);
        }
        return Ok(new { applied, changeRequest = (object?)null });
    }

    async Task<object> View(Guid userId, CancellationToken ct)
    {
        var s = await db.ProtectionSettings.FirstAsync(p => p.UserId == userId, ct);
        return new
        {
            s.SafeMode, s.WaitMinutes, s.ThresholdUnusual, s.ThresholdGuardian, s.ThresholdSource, s.InitialSetupDone,
            ActiveGuardianCount = await db.GuardianLinks.CountAsync(l => l.ProtectedUserId == userId && l.Status == "ACTIVE", ct),
            PendingChangeRequest = (object?)null,
        };
    }

    static void Check(bool ok, string message)
    {
        if (!ok) throw new ApiException("VALIDATION_ERROR", 400, message);
    }
}
