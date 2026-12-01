using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Auth;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Persistence;

namespace MoGuard.Api.Features.Wallet;

[ApiController]
[Authorize]
public class MeController(AppDbContext db) : ControllerBase
{
    // API Contract 3.2
    [HttpGet("/v1/me")]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var id = User.CurrentUserId();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new ApiException("UNAUTHORIZED", 401, "Thiếu hoặc sai thông tin đăng nhập.");
        var safeMode = await db.ProtectionSettings.Where(p => p.UserId == id).Select(p => p.SafeMode).FirstAsync(ct);
        var pendingTx = await db.GuardianRequests
            .Where(r => r.ProtectedUserId == id && r.Status == "PENDING")
            .Select(r => (Guid?)r.TransactionId).FirstOrDefaultAsync(ct);
        var unread = await db.Notifications.CountAsync(n => n.RecipientUserId == id && n.ReadAt == null, ct);
        return Ok(new
        {
            id = user.Id, phone = user.Phone, fullName = user.FullName,
            balance = await db.BalanceAsync(id, ct), safeMode,
            pendingGuardianTransactionId = pendingTx, unreadNotifications = unread,
        });
    }

    // The contract lists this endpoint but not its response; shape below is an assumption to confirm.
    // Cursor: (before, beforeId) of the last row, so rows sharing one timestamp are neither skipped nor repeated.
    [HttpGet("/v1/me/transactions")]
    public async Task<IActionResult> Transactions(DateTimeOffset? before, Guid? beforeId, int limit = 20, CancellationToken ct = default)
    {
        var id = User.CurrentUserId();
        limit = Math.Clamp(limit, 1, 100);
        var rows = await db.Transactions
            .Where(t => t.Status == "COMPLETED" && (t.SenderUserId == id || t.RecipientUserId == id)
                        && (before == null || t.CompletedAt < before
                            || (beforeId != null && t.CompletedAt == before && t.Id.CompareTo(beforeId.Value) < 0)))
            .OrderByDescending(t => t.CompletedAt).ThenByDescending(t => t.Id).Take(limit + 1)
            .Select(t => new
            {
                t.Id, t.Type, Direction = t.SenderUserId == id ? "OUT" : "IN", t.Amount, t.Note, t.CompletedAt,
                CounterpartName = t.SenderUserId == id
                    ? (t.RecipientType == "WALLET"
                        ? db.Users.Where(u => u.Id == t.RecipientUserId).Select(u => u.FullName).FirstOrDefault()
                        : db.BankDirectoryAccounts.Where(b => b.Id == t.RecipientBankAccountId).Select(b => b.HolderName).FirstOrDefault())
                    : db.Users.Where(u => u.Id == t.SenderUserId).Select(u => u.FullName).FirstOrDefault(),
            }).ToListAsync(ct);
        var page = rows.Take(limit).ToList();
        return Ok(new { items = page, nextBefore = rows.Count > limit ? page[^1].CompletedAt : null, nextBeforeId = rows.Count > limit ? page[^1].Id : (Guid?)null });
    }
}
