using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Ai;
using MoGuard.Api.Common.Audit;
using MoGuard.Api.Common.Auth;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Guardians;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Recipients;
using MoGuard.Api.Common.Time;

namespace MoGuard.Api.Features.Transfers;

public record TransferInput(
    [Required] string RecipientKey,
    [Range(1, long.MaxValue, ErrorMessage = "Số tiền phải lớn hơn 0.")] long Amount,
    [MaxLength(200, ErrorMessage = "Nội dung tối đa 200 ký tự.")] string? Note);

[ApiController]
[Authorize]
public class TransfersController(AppDbContext db, TransferService transfers, IClock clock, IConfiguration config) : ControllerBase
{
    static readonly Dictionary<string, string> NextAction = new()
    {
        ["ALLOW"] = "ENTER_PIN", ["WARN"] = "CONFIRM_WARNING", ["AI_VERIFY"] = "VERIFY", ["GUARDIAN_REQUIRED"] = "VERIFY",
    };

    [HttpPost("/v1/transfer-sessions")]
    public async Task<IActionResult> OpenSession(CancellationToken ct)
    {
        var session = new TransferSession { UserId = User.CurrentUserId() };
        db.TransferSessions.Add(session);
        await db.SaveChangesAsync(ct);
        return StatusCode(201, new { sessionId = session.Id });
    }

    // Same logic as submit, nothing is saved (API Contract 3.4).
    [HttpPost("/v1/transfer-sessions/{sessionId:guid}/preview")]
    public async Task<IActionResult> Preview(Guid sessionId, TransferInput req, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        await FindOpenSession(sessionId, me, ct);
        var v = await transfers.AssessAsync(me, await FindRecipient(req, me, ct), req.Amount, req.Note, await db.ChatSignalsAsync(sessionId, ct), ct);
        var hold = v.Mode == "SAFE" && v.Decision is "AI_VERIFY" or "GUARDIAN_REQUIRED" ? await db.ActiveHoldAsync(me, req.RecipientKey, clock.UtcNow, ct) : null;
        return Ok(new
        {
            decision = v.Decision, redWarning = v.RedWarning, reasons = v.Reasons,
            hint = hold is null ? v.Hint : AiRules.HoldHint(hold, clock.UtcNow), // FR-GRD-18
            aiHoldCarryOver = hold is null ? null : new { hold.DetectedAt, hold.HoldUntil, hold.ScenarioType },
        });
    }

    [HttpPost("/v1/transfer-sessions/{sessionId:guid}/submit")]
    public async Task<IActionResult> Submit(Guid sessionId, TransferInput req, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        await FindOpenSession(sessionId, me, ct);
        var recipient = await FindRecipient(req, me, ct);
        await WaitForChatChecksAsync(sessionId, ct); // BR-09
        var chatSignals = await db.ChatSignalsAsync(sessionId, ct);
        var v = await transfers.AssessAsync(me, recipient, req.Amount, req.Note, chatSignals, ct);

        // Everything below runs under the sender lock, so it cannot overwrite a confirm or a guardian decision that finishes at the same time.
        await using var dbTx = await db.LockUserAsync(me, ct);
        await GuardianTimers.SweepAsync(db, clock, me, ct);
        db.ChangeTracker.Clear();

        // BR-39: a SCAM_LIKELY verdict on this recipient in the last 24 hours holds the transfer without a new story.
        var hold = v.Mode == "SAFE" && v.Decision is "AI_VERIFY" or "GUARDIAN_REQUIRED" ? await db.ActiveHoldAsync(me, recipient.Key, clock.UtcNow, ct) : null;
        if (hold is not null) v = v with { Reasons = ["Tài khoản này vừa được AI nhận ra dấu hiệu lừa đảo, giao dịch được tạm giữ chờ người thân duyệt", .. v.Reasons.Take(1)] }; // shown to guardians (API Contract 3.9)
        if (v.Decision == "GUARDIAN_REQUIRED" || hold is not null)
        {
            var pending = await db.Transactions.Where(t => t.SenderUserId == me && t.Status == "GUARDIAN_PENDING" && t.SessionId != sessionId)
                .Select(t => (Guid?)t.Id).FirstOrDefaultAsync(ct); // BR-16, checked before the story so the user does not tell it for nothing (FR-GRD-14)
            if (pending is not null)
                throw new ApiException("GUARDIAN_PENDING_EXISTS", 409, "Bạn đang có một giao dịch chờ người thân xác nhận.", new { transactionId = pending });
        }

        // The user edited and pressed Transfer again: the earlier attempt in this session is replaced, its guardians told (FR-GRD-11).
        // Saved first so its request leaves PENDING before the new one is inserted (BR-16 unique index).
        await transfers.CancelAsync(await db.Transactions.Where(t => t.SessionId == sessionId
            && t.Status != "COMPLETED" && t.Status != "CANCELLED" && t.Status != "EXPIRED").ToListAsync(ct), ct);
        await db.SaveChangesAsync(ct);

        var tx = Transaction.NewTransfer(sessionId, me, recipient, req.Amount, req.Note, v.Decision, hold is not null);
        db.Transactions.Add(tx);
        db.Assessments.Add(v.ToAssessment(tx.Id));
        db.Log(me, "ASSESSMENT_FINAL", "TRANSACTION", tx.Id, new { kind = v.Kind, mode = v.Mode, decision = v.Decision, v.RedWarning, v.LatencyMs, carryOverHold = hold is not null });
        if (tx.Status == "VERIFYING")
            db.Verifications.Add(new Common.Persistence.Verification { TransactionId = tx.Id, UserId = me, StartDecision = v.Decision }); // FR-VER-02
        var request = tx.Status == "GUARDIAN_PENDING"
            ? await db.OpenGuardianRequestAsync(tx, 1, clock.UtcNow, config.GetValue<bool>("DEMO_MODE"), null, ct,
                chatSignals.Count > 0 ? JsonSerializer.Serialize(chatSignals, JsonSerializerOptions.Web) : null, null) // no new story, so no AI summary
            : null;
        await db.SaveChangesAsync(ct);
        if (dbTx is not null) await dbTx.CommitAsync(ct);
        return StatusCode(201, new
        {
            transactionId = tx.Id, status = tx.Status, decision = v.Decision, redWarning = v.RedWarning, aiHold = tx.AiHold,
            reasons = v.Reasons, nextAction = tx.Status switch { "GUARDIAN_PENDING" => "WAIT_GUARDIAN", "VERIFYING" => "VERIFY", _ => NextAction[v.Decision] },
            guardianRequest = request is null ? null : await db.RequestViewAsync(request, ct),
        });
    }

    // BR-09: a chat check still running when the user presses Transfer is waited for, at most 8 seconds.
    async Task WaitForChatChecksAsync(Guid sessionId, CancellationToken ct)
    {
        var until = DateTime.UtcNow + AiRules.ChatWait;
        while (await db.ChatChecks.AsNoTracking().AnyAsync(c => c.SessionId == sessionId && c.Status == "PROCESSING", ct) && DateTime.UtcNow < until)
            await Task.Delay(200, ct);
    }

    async Task<TransferSession> FindOpenSession(Guid id, Guid userId, CancellationToken ct)
    {
        var s = await db.TransferSessions.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct)
            ?? throw new ApiException("NOT_FOUND", 404, "Không tìm thấy phiên chuyển tiền.");
        return s.Status == "OPEN" ? s
            : throw new ApiException("INVALID_STATE", 409, "Phiên chuyển tiền đã đóng.", new { currentStatus = s.Status });
    }

    async Task<Recipient> FindRecipient(TransferInput req, Guid me, CancellationToken ct)
    {
        var r = await db.FindByKeyAsync(req.RecipientKey, ct)
            ?? throw new ApiException("RECIPIENT_NOT_FOUND", 404, "Không tìm thấy người nhận.");
        return r.UserId == me ? throw new ApiException("VALIDATION_ERROR", 400, "Không thể chuyển tiền cho chính mình.") : r;
    }
}
