using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using MoGuard.Api.RiskEngine;

namespace MoGuard.Api.Common.Persistence;

public static class Ledger
{
    // The history sent to the Risk Engine: completed transfers of the last 180 days (DEC-28), scam-marked ones flagged (BR-24).
    public static Task<List<ScoreHistoryItem>> ScoreHistoryAsync(this AppDbContext db, Guid userId, DateTimeOffset now, CancellationToken ct = default)
    {
        var since = now.AddDays(-180);
        return db.Transactions
            .Where(t => t.SenderUserId == userId && t.Type == "TRANSFER" && t.Status == "COMPLETED" && t.CompletedAt >= since)
            .Select(t => new ScoreHistoryItem(t.RecipientKey, t.Amount, t.CompletedAt!.Value, t.MarkedScamAt != null))
            .ToListAsync(ct);
    }

    // Balance is never stored: money received minus money sent, COMPLETED transactions only (BR-36).
    // asOf: the balance right after that moment, used to repeat an old confirm answer exactly.
    public static async Task<long> BalanceAsync(this AppDbContext db, Guid userId, CancellationToken ct = default, DateTimeOffset? asOf = null)
    {
        var done = db.Transactions.Where(t => t.Status == "COMPLETED" && (asOf == null || t.CompletedAt <= asOf));
        var received = await done.Where(t => t.RecipientUserId == userId).SumAsync(t => (long?)t.Amount, ct) ?? 0;
        var sent = await done.Where(t => t.SenderUserId == userId).SumAsync(t => (long?)t.Amount, ct) ?? 0;
        return received - sent;
    }

    // Serializes money movement per sender: row lock inside a database transaction (Data Model 5). Commit the result.
    // Returns null on non-relational providers (the in-memory test database has no transactions or locks), and when a transaction is
    // already open: the caller is inside a lock taken for the same user, which the outer code commits. Lock one user per transaction.
    public static async Task<IDbContextTransaction?> LockUserAsync(this AppDbContext db, Guid userId, CancellationToken ct = default)
    {
        if (!db.Database.IsRelational() || db.Database.CurrentTransaction is not null) return null;
        var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM users WHERE id = {userId} FOR UPDATE", ct);
        return tx;
    }
}
