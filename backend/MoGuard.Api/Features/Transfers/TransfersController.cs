using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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
        ["ALLOW"] = "ENTER_PIN", ["WARN"] = "CONFIRM_WARNING", ["AI_VERIFY"] = "VERIFY", ["GUARDIAN_REQUIRED"] = "WAIT_GUARDIAN",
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
        var v = await transfers.AssessAsync(me, await FindRecipient(req, me, ct), req.Amount, req.Note, ct);
        return Ok(new { decision = v.Decision, redWarning = v.RedWarning, reasons = v.Reasons, hint = v.Hint });
    }

    [HttpPost("/v1/transfer-sessions/{sessionId:guid}/submit")]
    public async Task<IActionResult> Submit(Guid sessionId, TransferInput req, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        await FindOpenSession(sessionId, me, ct);
        var recipient = await FindRecipient(req, me, ct);
        var v = await transfers.AssessAsync(me, recipient, req.Amount, req.Note, ct);

        // Everything below runs under the sender lock, so it cannot overwrite a confirm or a guardian decision that finishes at the same time.
        await using var dbTx = await db.LockUserAsync(me, ct);
        await GuardianTimers.SweepAsync(db, clock, me, ct);
        db.ChangeTracker.Clear();

        if (v.Decision == "GUARDIAN_REQUIRED")
        {
            var pending = await db.Transactions.Where(t => t.SenderUserId == me && t.Status == "GUARDIAN_PENDING" && t.SessionId != sessionId)
                .Select(t => (Guid?)t.Id).FirstOrDefaultAsync(ct); // BR-16
            if (pending is not null)
                throw new ApiException("GUARDIAN_PENDING_EXISTS", 409, "Bạn đang có một giao dịch chờ người thân xác nhận.", new { transactionId = pending });
        }

        // The user edited and pressed Transfer again: the earlier attempt in this session is replaced, its guardians told (FR-GRD-11).
        // Saved first so its request leaves PENDING before the new one is inserted (BR-16 unique index).
        await transfers.CancelAsync(await db.Transactions.Where(t => t.SessionId == sessionId
            && t.Status != "COMPLETED" && t.Status != "CANCELLED" && t.Status != "EXPIRED").ToListAsync(ct), ct);
        await db.SaveChangesAsync(ct);

        var tx = Transaction.NewTransfer(sessionId, me, recipient, req.Amount, req.Note, v.Decision);
        db.Transactions.Add(tx);
        db.Assessments.Add(v.ToAssessment(tx.Id));
        db.Log(me, "ASSESSMENT_FINAL", "TRANSACTION", tx.Id, new { kind = v.Kind, mode = v.Mode, decision = v.Decision, v.RedWarning, v.LatencyMs });
        var request = v.Decision == "GUARDIAN_REQUIRED"
            ? await db.OpenGuardianRequestAsync(tx, 1, clock.UtcNow, config.GetValue<bool>("DEMO_MODE"), null, ct)
            : null;
        await db.SaveChangesAsync(ct);
        if (dbTx is not null) await dbTx.CommitAsync(ct);
        return StatusCode(201, new
        {
            transactionId = tx.Id, status = tx.Status, decision = v.Decision, redWarning = v.RedWarning,
            reasons = v.Reasons, nextAction = NextAction[v.Decision],
            guardianRequest = request is null ? null : await db.RequestViewAsync(request, ct),
        });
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
