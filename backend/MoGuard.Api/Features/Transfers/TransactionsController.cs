using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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

public record ConfirmInput([Required] string Pin);
public record SelfConfirmInput([Required] string Pin, bool Acknowledged);

[ApiController]
[Authorize]
public class TransactionsController(AppDbContext db, IClock clock, TransferService transfers, IConfiguration config) : ControllerBase
{
    // Detail for the sender (API Contract 3.8). Due guardian timers are applied first, so the polling screen never lags the clock.
    [HttpGet("/v1/transactions/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        await GuardianTimers.SweepAsync(db, clock, User.CurrentUserId(), ct);
        db.ChangeTracker.Clear();
        var tx = await Find(id, ct);
        var recipient = await db.FindByKeyAsync(tx.RecipientKey, ct);
        var assessment = await db.Assessments.Where(a => a.TransactionId == id).OrderByDescending(a => a.CreatedAt).FirstOrDefaultAsync(ct);
        var reasons = assessment?.Reasons;
        var request = await db.LatestRequestAsync(id, ct);
        var v = await db.Verifications.Where(x => x.TransactionId == id && x.Verdict != null).FirstOrDefaultAsync(ct);
        var carry = tx.AiHoldSource == "CARRY_OVER" ? await db.ActiveHoldAsync(tx.SenderUserId!.Value, tx.RecipientKey, tx.CreatedAt.AddSeconds(1), ct) : null;
        return Ok(new
        {
            transactionId = tx.Id, status = tx.Status, decision = tx.FinalDecision, aiHold = tx.AiHold, recipient = recipient?.ToView(),
            redWarning = assessment?.HasRedWarning ?? false, completedAt = tx.CompletedAt, isScam = tx.MarkedScamAt != null,
            amount = tx.Amount, note = tx.Note,
            verification = v is null ? null : new { verdict = v.Verdict, scenarioType = v.ScenarioType },
            aiHoldCarryOver = carry is null ? null : new { carry.DetectedAt, carry.HoldUntil, carry.ScenarioType },
            reasons = JsonSerializer.Deserialize<string[]>(reasons ?? "[]"),
            guardianRequest = request is null ? null : await db.RequestViewAsync(request, ct),
        });
    }

    // Proceed, cancel, confirm, self-confirm and resend all run under the sender lock, so none can overwrite the result of another.
    [HttpPost("/v1/transactions/{id:guid}/proceed")]
    public async Task<IActionResult> Proceed(Guid id, CancellationToken ct)
    {
        await using var dbTx = await db.LockUserAsync(User.CurrentUserId(), ct);
        var tx = await Find(id, ct);
        tx.Proceed();
        await db.SaveChangesAsync(ct);
        if (dbTx is not null) await dbTx.CommitAsync(ct);
        return Ok(new { status = tx.Status, nextAction = "ENTER_PIN" });
    }

    [HttpPost("/v1/transactions/{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        await using var dbTx = await db.LockUserAsync(User.CurrentUserId(), ct);
        var tx = await Find(id, ct);
        await transfers.CancelAsync([tx], ct);
        await CloseSession(tx);
        await db.SaveChangesAsync(ct);
        if (dbTx is not null) await dbTx.CommitAsync(ct);
        return Ok(new { status = tx.Status });
    }

    // Money leaves only in confirm and self-confirm. A replay of a finished one returns the answer given at the time and debits nothing more.
    [HttpPost("/v1/transactions/{id:guid}/confirm")]
    public Task<IActionResult> Confirm(Guid id, ConfirmInput req, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct) =>
        Pay(id, req.Pin, idempotencyKey, selfConfirm: false, ct);

    // BR-15: after the wait ran out with no answer, the user ticks the acknowledgement and enters the PIN.
    [HttpPost("/v1/transactions/{id:guid}/self-confirm")]
    public Task<IActionResult> SelfConfirm(Guid id, SelfConfirmInput req, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        if (!req.Acknowledged)
            throw new ApiException("VALIDATION_ERROR", 400, "Bạn cần xác nhận đã hiểu rủi ro (acknowledged phải là true).");
        return Pay(id, req.Pin, idempotencyKey, selfConfirm: true, ct);
    }

    // BR-15, FR-GRD-16: a new request to every ACTIVE guardian, same wait and reminder as the first; the 24-hour deadline is kept.
    [HttpPost("/v1/transactions/{id:guid}/guardian-request/resend")]
    public async Task<IActionResult> Resend(Guid id, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        await using var dbTx = await db.LockUserAsync(me, ct);
        await GuardianTimers.SweepAsync(db, clock, me, ct);
        db.ChangeTracker.Clear();

        var tx = await Find(id, ct);
        tx.EnsureSelfConfirmable();
        var last = await db.LatestRequestAsync(id, ct) ?? throw new ApiException("INVALID_STATE", 409, "Giao dịch chưa có yêu cầu người thân.");
        if (last.SelfConfirmDeadline <= clock.UtcNow)
            throw new ApiException("INVALID_STATE", 409, "Đã quá thời hạn gửi lại yêu cầu.", new { currentStatus = "EXPIRED" });
        var other = await db.GuardianRequests.Where(r => r.ProtectedUserId == me && r.Status == "PENDING")
            .Select(r => (Guid?)r.TransactionId).FirstOrDefaultAsync(ct); // BR-16
        if (other is not null)
            throw new ApiException("GUARDIAN_PENDING_EXISTS", 409, "Bạn đang có một giao dịch chờ người thân xác nhận.", new { transactionId = other });

        tx.Resend();
        // The AI summary and the hold are copied from the first send (FR-GRD-16, FR-GRD-17).
        var request = await db.OpenGuardianRequestAsync(tx, last.Round + 1, clock.UtcNow, config.GetValue<bool>("DEMO_MODE"), last.SelfConfirmDeadline, ct,
            last.ChatSignalsSnapshot, last.AiSummarySnapshot);
        await db.SaveChangesAsync(ct);
        if (dbTx is not null) await dbTx.CommitAsync(ct);

        var assessment = await db.Assessments.Where(a => a.TransactionId == id).OrderByDescending(a => a.CreatedAt).FirstAsync(ct);
        return Ok(new
        {
            transactionId = tx.Id, status = tx.Status, decision = tx.FinalDecision, aiHold = tx.AiHold, redWarning = assessment.HasRedWarning,
            reasons = JsonSerializer.Deserialize<string[]>(assessment.Reasons), nextAction = "WAIT_GUARDIAN",
            guardianRequest = await db.RequestViewAsync(request, ct),
        });
    }

    async Task<IActionResult> Pay(Guid id, string pin, string? idempotencyKey, bool selfConfirm, CancellationToken ct)
    {
        if (!Guid.TryParse(idempotencyKey, out _))
            throw new ApiException("VALIDATION_ERROR", 400, "Thiếu hoặc sai header Idempotency-Key (UUID).");
        var me = User.CurrentUserId();
        var tx = await Find(id, ct);
        if (tx.Status == "COMPLETED") return await Done(tx, ct);
        if (selfConfirm && tx.AiHold) // BR-39: a held transfer goes only with a guardian's approval
            throw new ApiException("AI_HOLD_ACTIVE", 409, "Giao dịch đang bị tạm giữ, chỉ đi được khi người thân duyệt.");
        await EnsureReady(tx, selfConfirm, ct);

        var user =await db.Users.FirstAsync(u => u.Id == me, ct);
        if (!BCrypt.Net.BCrypt.Verify(pin, user.PinHash))
            throw new ApiException("INVALID_PIN", 422, "PIN không đúng.");

        await using var dbTx = await db.LockUserAsync(me, ct);
        await db.Entry(tx).ReloadAsync(ct); // another request may have changed it while we waited for the lock
        if (tx.Status == "COMPLETED") return await Done(tx, ct);
        await EnsureReady(tx, selfConfirm, ct);

        var request = await db.LatestRequestAsync(id, ct);
        if (selfConfirm && request is not null && request.SelfConfirmDeadline <= clock.UtcNow) // BR-15, ahead of the timer
            throw new ApiException("INVALID_STATE", 409, "Đã quá thời hạn tự xác nhận.", new { currentStatus = "EXPIRED" });
        if (tx.Status == "APPROVED") EnsureApprovalValid(request);
        var balance = await db.BalanceAsync(me, ct);
        if (balance < tx.Amount) throw new ApiException("INSUFFICIENT_BALANCE", 422, "Số dư không đủ để thực hiện giao dịch.");

        tx.Complete(clock.UtcNow, selfConfirm);
        await CloseSession(tx);
        await SaveMemoryAsync(tx, ct);
        if (request is not null && tx.CompletedVia is "GUARDIAN_APPROVAL" or "SELF_CONFIRM")
        {
            // FR-GRD-08, FR-GRD-10: the guardians who were asked are told when the money goes.
            var template = selfConfirm ? "N09" : "N14";
            await db.NotifyRequestTargetsAsync(request.Id, template, new { requestId = request.Id, protectedName = user.FullName, amount = tx.Amount }, ct);
        }
        if (selfConfirm) db.Log(me, "SELF_CONFIRMED", "TRANSACTION", tx.Id, new { tx.Amount });
        await db.SaveChangesAsync(ct);
        if (dbTx is not null) await dbTx.CommitAsync(ct);
        return Ok(new { status = tx.Status, balance = balance - tx.Amount });
    }

    // An approval that ran out (BR-13) is reported as APPROVAL_EXPIRED even after the timer has already marked the transaction EXPIRED.
    async Task EnsureReady(Transaction tx, bool selfConfirm, CancellationToken ct)
    {
        if (selfConfirm) { tx.EnsureSelfConfirmable(); return; }
        if (tx.Status == "EXPIRED" && (await db.LatestRequestAsync(tx.Id, ct))?.Status == "APPROVED")
            throw new ApiException("APPROVAL_EXPIRED", 409, "Đã quá thời gian hiệu lực của lần duyệt.");
        tx.EnsureConfirmable();
    }

    // BR-27: the sender may mark any of their completed transfers; a guardian only one they were asked to confirm. Repeating it changes nothing.
    // The mark does not touch any balance. It drops the transfer from learning (history sent to the engine) and from the memories (BR-40).
    [HttpPost("/v1/transactions/{id:guid}/mark-scam")]
    public async Task<IActionResult> MarkScam(Guid id, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        var tx = await db.Transactions.FirstOrDefaultAsync(t => t.Id == id && t.Type == "TRANSFER", ct)
            ?? throw new ApiException("NOT_FOUND", 404, "Không tìm thấy giao dịch.");
        var allowed = tx.SenderUserId == me || await (from r in db.GuardianRequests join g in db.GuardianRequestTargets on r.Id equals g.RequestId
                                                      where r.TransactionId == id && g.GuardianUserId == me select r.Id).AnyAsync(ct);
        if (!allowed) throw new ApiException("FORBIDDEN", 403, "Bạn không có quyền đánh dấu giao dịch này.");
        if (tx.Status != "COMPLETED")
            throw new ApiException("INVALID_STATE", 409, "Chỉ đánh dấu được giao dịch đã hoàn tất.", new { currentStatus = tx.Status });

        if (tx.MarkedScamAt is null)
        {
            tx.MarkedScamBy = me;
            tx.MarkedScamAt = clock.UtcNow;
            db.ContextMemories.RemoveRange(await db.ContextMemories.Where(m => m.SourceTransactionId == id).ToListAsync(ct));
            db.Log(me, "MARKED_SCAM", "TRANSACTION", id, new { tx.Amount });
            await db.SaveChangesAsync(ct);
        }
        return Ok(new { transactionId = tx.Id, isScam = true, markedAt = tx.MarkedScamAt });
    }

    // BR-40: features from the story are kept only after a PIN transfer following WARN, or a guardian approval; never after
    // SCAM_LIKELY or a self-confirm.
    async Task SaveMemoryAsync(Transaction tx, CancellationToken ct)
    {
        var v = await db.Verifications.FirstOrDefaultAsync(x => x.TransactionId == tx.Id, ct);
        if (v?.MemoryFeatures is null || v.Verdict == "SCAM_LIKELY" || tx.CompletedVia == "SELF_CONFIRM") return;
        var f = JsonSerializer.Deserialize<MemoryFeatureJson>(v.MemoryFeatures, JsonSerializerOptions.Web)!;
        db.ContextMemories.Add(new ContextMemory
        {
            UserId = tx.SenderUserId!.Value, RecipientKey = tx.RecipientKey, SourceTransactionId = tx.Id, Purpose = f.Purpose,
            Relation = f.Relation, IsRecurring = f.IsRecurring, ScenarioType = f.ScenarioType,
        });
    }

    record MemoryFeatureJson(string Purpose, string Relation, bool IsRecurring, string ScenarioType);

    async Task<IActionResult> Done(Transaction tx, CancellationToken ct) =>
        Ok(new { status = tx.Status, balance = await db.BalanceAsync(tx.SenderUserId!.Value, ct, tx.CompletedAt) });

    async Task<Transaction> Find(Guid id, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        return await db.Transactions.FirstOrDefaultAsync(t => t.Id == id && t.SenderUserId == me, ct)
            ?? throw new ApiException("NOT_FOUND", 404, "Không tìm thấy giao dịch.");
    }

    // BR-13: an approval is valid for 15 minutes.
    void EnsureApprovalValid(GuardianRequest? request)
    {
        if (request is not { Status: "APPROVED", ApprovalExpiresAt: { } expires } || expires <= clock.UtcNow)
            throw new ApiException("APPROVAL_EXPIRED", 409, "Đã quá thời gian hiệu lực của lần duyệt.");
    }

    async Task CloseSession(Transaction tx)
    {
        if (tx.SessionId is { } sid && await db.TransferSessions.FindAsync(sid) is { } s) s.Close(clock.UtcNow);
    }
}
