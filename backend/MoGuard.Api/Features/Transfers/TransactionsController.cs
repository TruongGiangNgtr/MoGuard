using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Auth;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Recipients;
using MoGuard.Api.Common.Time;

namespace MoGuard.Api.Features.Transfers;

public record ConfirmInput([Required] string Pin);

[ApiController]
[Authorize]
public class TransactionsController(AppDbContext db, IClock clock, TransferService transfers) : ControllerBase
{
    // Detail for the sender; guardianRequest stays null until Phase 4 (API Contract 3.8).
    [HttpGet("/v1/transactions/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var tx = await Find(id, ct);
        var recipient = await db.FindByKeyAsync(tx.RecipientKey, ct);
        var reasons = await db.Assessments.Where(a => a.TransactionId == id).OrderByDescending(a => a.CreatedAt)
            .Select(a => a.Reasons).FirstOrDefaultAsync(ct);
        return Ok(new
        {
            transactionId = tx.Id, status = tx.Status, decision = tx.FinalDecision, recipient = recipient?.ToView(),
            amount = tx.Amount, note = tx.Note,
            reasons = JsonSerializer.Deserialize<string[]>(reasons ?? "[]"),
            guardianRequest = (object?)null,
        });
    }

    // Proceed, cancel and confirm all run under the sender lock, so none can overwrite the result of another.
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

    // Money leaves only here. A replay of a finished confirm returns the answer given at the time and debits nothing more.
    [HttpPost("/v1/transactions/{id:guid}/confirm")]
    public async Task<IActionResult> Confirm(Guid id, ConfirmInput req, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        if (!Guid.TryParse(idempotencyKey, out _))
            throw new ApiException("VALIDATION_ERROR", 400, "Thiếu hoặc sai header Idempotency-Key (UUID).");
        var me = User.CurrentUserId();
        var tx = await Find(id, ct);
        if (tx.Status == "COMPLETED") return await Done(tx, ct);
        tx.EnsureConfirmable();

        var user = await db.Users.FirstAsync(u => u.Id == me, ct);
        if (!BCrypt.Net.BCrypt.Verify(req.Pin, user.PinHash))
            throw new ApiException("INVALID_PIN", 422, "PIN không đúng.");

        await using var dbTx = await db.LockUserAsync(me, ct);
        await db.Entry(tx).ReloadAsync(ct); // another request may have changed it while we waited for the lock
        if (tx.Status == "COMPLETED") return await Done(tx, ct);
        tx.EnsureConfirmable();

        if (tx.Status == "APPROVED") await EnsureApprovalValid(id, ct);
        var balance = await db.BalanceAsync(me, ct);
        if (balance < tx.Amount) throw new ApiException("INSUFFICIENT_BALANCE", 422, "Số dư không đủ để thực hiện giao dịch.");

        tx.Complete(clock.UtcNow);
        await CloseSession(tx);
        await db.SaveChangesAsync(ct);
        if (dbTx is not null) await dbTx.CommitAsync(ct);
        return Ok(new { status = tx.Status, balance = balance - tx.Amount });
    }

    async Task<IActionResult> Done(Transaction tx, CancellationToken ct) =>
        Ok(new { status = tx.Status, balance = await db.BalanceAsync(tx.SenderUserId!.Value, ct, tx.CompletedAt) });

    async Task<Transaction> Find(Guid id, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        return await db.Transactions.FirstOrDefaultAsync(t => t.Id == id && t.SenderUserId == me, ct)
            ?? throw new ApiException("NOT_FOUND", 404, "Không tìm thấy giao dịch.");
    }

    // BR-13: an approval is valid for 15 minutes.
    async Task EnsureApprovalValid(Guid transactionId, CancellationToken ct)
    {
        var expires = await db.GuardianRequests.Where(r => r.TransactionId == transactionId && r.Status == "APPROVED")
            .OrderByDescending(r => r.Round).Select(r => r.ApprovalExpiresAt).FirstOrDefaultAsync(ct);
        if (expires is null || expires < clock.UtcNow)
            throw new ApiException("APPROVAL_EXPIRED", 409, "Đã quá thời gian hiệu lực của lần duyệt.");
    }

    async Task CloseSession(Transaction tx)
    {
        if (tx.SessionId is { } sid && await db.TransferSessions.FindAsync(sid) is { } s) s.Close(clock.UtcNow);
    }
}
