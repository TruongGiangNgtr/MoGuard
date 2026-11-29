using Microsoft.EntityFrameworkCore;

namespace MoGuard.Api.Common.Persistence;

public static class Ledger
{
    // Balance is never stored: money received minus money sent, COMPLETED transactions only (BR-36).
    public static async Task<long> BalanceAsync(this AppDbContext db, Guid userId, CancellationToken ct = default)
    {
        var received = await db.Transactions
            .Where(t => t.Status == "COMPLETED" && t.RecipientUserId == userId)
            .SumAsync(t => (long?)t.Amount, ct) ?? 0;
        var sent = await db.Transactions
            .Where(t => t.Status == "COMPLETED" && t.SenderUserId == userId)
            .SumAsync(t => (long?)t.Amount, ct) ?? 0;
        return received - sent;
    }
}
