using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Audit;
using MoGuard.Api.Common.Auth;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Guardians;
using MoGuard.Api.Common.Notifications;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Recipients;
using MoGuard.Api.Common.Time;

namespace MoGuard.Api.Features.GuardianRequests;

public record DecisionInput([Required, RegularExpression("^(APPROVE|REJECT)$", ErrorMessage = "decision chỉ nhận APPROVE hoặc REJECT.")] string Decision);

[ApiController]
[Authorize]
public class GuardianRequestsController(AppDbContext db, IClock clock) : ControllerBase
{
    // What the guardian may see (API Contract 3.9, FR-GRD-04, BR-34): the request only. No balance, no other transactions, no original images.
    [HttpGet("/v1/guardian-requests/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        var (protectedUserId, _) = await FindAsTarget(id, me, ct);
        await GuardianTimers.SweepAsync(db, clock, protectedUserId, ct); // so an elapsed wait shows as expired right away
        db.ChangeTracker.Clear();

        var req = await db.GuardianRequests.FirstAsync(r => r.Id == id, ct);
        var target = await db.GuardianRequestTargets.FirstAsync(t => t.RequestId == id && t.GuardianUserId == me, ct);
        if (target.SeenAt is null)
        {
            target.SeenAt = clock.UtcNow;
            await db.SaveChangesAsync(ct);
        }

        var tx = await db.Transactions.FirstAsync(t => t.Id == req.TransactionId, ct);
        var owner = await db.Users.Where(u => u.Id == req.ProtectedUserId).Select(u => new { name = u.FullName, phone = u.Phone }).FirstAsync(ct);
        var recipient = await db.FindByKeyAsync(tx.RecipientKey, ct);
        var assessment = await db.Assessments.Where(a => a.TransactionId == tx.Id).OrderByDescending(a => a.CreatedAt).FirstOrDefaultAsync(ct);
        var decidedByName = req.DecidedBy is { } d ? await db.Users.Where(u => u.Id == d).Select(u => u.FullName).FirstOrDefaultAsync(ct) : null;
        return Ok(new
        {
            requestId = req.Id, status = req.Status, protectedUser = owner, amount = tx.Amount,
            transactionId = tx.Id, transactionStatus = tx.Status, isScam = tx.MarkedScamAt != null,
            recipient = new
            {
                displayName = recipient?.DisplayName, bankCode = recipient?.BankCode, maskedAccount = recipient?.MaskedAccount ?? Mask(recipient?.Phone),
                familiarity = assessment?.Familiarity,
            },
            reasons = JsonSerializer.Deserialize<string[]>(assessment?.Reasons ?? "[]"),
            chatSignals = JsonSerializer.Deserialize<JsonElement>(req.ChatSignalsSnapshot ?? "[]"),
            aiHold = req.AiHold, aiSummary = req.AiSummarySnapshot is null ? (JsonElement?)null : JsonSerializer.Deserialize<JsonElement>(req.AiSummarySnapshot), // FR-GRD-04
            waitUntil = req.WaitUntil, approvalExpiresAt = req.ApprovalExpiresAt, decidedByName,
        });
    }

    // BR-12: the first answer wins. The decision and every other change to the same user's money flow (cancel, confirm, timers)
    // run under one row lock, so exactly one of two simultaneous answers sees PENDING.
    [HttpPost("/v1/guardian-requests/{id:guid}/decision")]
    public async Task<IActionResult> Decide(Guid id, DecisionInput req, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        var (protectedUserId, _) = await FindAsTarget(id, me, ct);
        await using var dbTx = await db.LockUserAsync(protectedUserId, ct);
        await GuardianTimers.SweepAsync(db, clock, protectedUserId, ct);
        db.ChangeTracker.Clear();

        var request = await db.GuardianRequests.FirstAsync(r => r.Id == id, ct);
        if (request.Status is "APPROVED" or "REJECTED")
        {
            var by = await db.Users.Where(u => u.Id == request.DecidedBy).Select(u => u.FullName).FirstOrDefaultAsync(ct);
            throw new ApiException("REQUEST_ALREADY_DECIDED", 409, "Người thân khác đã xử lý yêu cầu này.", new { decidedByName = by });
        }
        if (request.Status != "PENDING")
            throw new ApiException("REQUEST_EXPIRED", 409, "Yêu cầu này đã hết hạn.");

        var tx = await db.Transactions.FirstAsync(t => t.Id == request.TransactionId, ct);
        var guardianName = await db.Users.Where(u => u.Id == me).Select(u => u.FullName).FirstAsync(ct);
        var approve = req.Decision == "APPROVE";
        if (approve)
        {
            request.Approve(me, clock.UtcNow);
            tx.Approve(); // BR-13: valid 15 minutes, for this amount and this recipient only
        }
        else
        {
            request.Reject(me, clock.UtcNow);
            tx.Cancel(); // BR-14
            if (tx.SessionId is { } sid && await db.TransferSessions.FindAsync([sid], ct) is { } session) session.Close(clock.UtcNow);
        }
        db.Notify(request.ProtectedUserId, "N07", new { transactionId = tx.Id, decision = request.Status, guardianName }, "TRANSACTION", tx.Id);
        db.Log(me, approve ? "GUARDIAN_APPROVED" : "GUARDIAN_REJECTED", "GUARDIAN_REQUEST", request.Id, new { transactionId = tx.Id });
        await db.SaveChangesAsync(ct);
        if (dbTx is not null) await dbTx.CommitAsync(ct);
        return Ok(new { requestId = request.Id, status = request.Status });
    }

    // Only a guardian the request was sent to may look at it or answer it.
    async Task<(Guid ProtectedUserId, Guid RequestId)> FindAsTarget(Guid requestId, Guid guardianId, CancellationToken ct)
    {
        var owner = await db.GuardianRequests.Where(r => r.Id == requestId).Select(r => (Guid?)r.ProtectedUserId).FirstOrDefaultAsync(ct)
            ?? throw new ApiException("NOT_FOUND", 404, "Không tìm thấy yêu cầu.");
        if (!await db.GuardianRequestTargets.AnyAsync(t => t.RequestId == requestId && t.GuardianUserId == guardianId, ct))
            throw new ApiException("FORBIDDEN", 403, "Bạn không phải người thân được gửi yêu cầu này.");
        // BR-21: leaving takes effect at once. The request keeps running for the others, but whoever left can no longer see or answer it.
        if (!await db.GuardianLinks.AnyAsync(l => l.ProtectedUserId == owner && l.GuardianUserId == guardianId && l.Status == "ACTIVE", ct))
            throw new ApiException("FORBIDDEN", 403, "Bạn không còn là người thân của người này.");
        return (owner, requestId);
    }

    static string? Mask(string? phone) => phone is { Length: >= 4 } ? "•••• " + phone[^4..] : null; // BR-34
}
