using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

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

    // Serializes money movement per sender: row lock inside a database transaction (Data Model 5). Commit the result.
    // Returns null on non-relational providers (the in-memory test database has no transactions or locks).
    public static async Task<IDbContextTransaction?> LockUserAsync(this AppDbContext db, Guid userId, CancellationToken ct = default)
    {
        if (!db.Database.IsRelational()) return null;
        var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM users WHERE id = {userId} FOR UPDATE", ct);
        return tx;
    }
}
