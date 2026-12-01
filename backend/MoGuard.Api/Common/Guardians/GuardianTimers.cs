using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Notifications;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Time;

namespace MoGuard.Api.Common.Guardians;

// The time rules of the guardian flow (API Contract 4). Only timestamps stored in the database decide anything, so a restart
// loses nothing. Each user is handled under the same row lock as money movement and decisions, so a due step cannot race them.
// Called by the timer job every 5 seconds, and for one user before that user's own screens are read.
public static class GuardianTimers
{
    public static async Task SweepAsync(AppDbContext db, IClock clock, Guid? onlyUserId, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var users = await db.GuardianRequests
            .Where(r => onlyUserId == null || r.ProtectedUserId == onlyUserId)
            .Where(r => (r.Status == "PENDING" && (r.WaitUntil <= now || r.SelfConfirmDeadline <= now || (!r.Reminded && r.RemindAt <= now)))
                || (r.Status == "APPROVED" && r.ApprovalExpiresAt <= now && db.Transactions.Any(t => t.Id == r.TransactionId && t.Status == "APPROVED"))
                || (r.Status == "WAIT_EXPIRED" && r.SelfConfirmDeadline <= now && db.Transactions.Any(t => t.Id == r.TransactionId && t.Status == "SELF_CONFIRM_AVAILABLE")))
            .Select(r => r.ProtectedUserId).Distinct().ToListAsync(ct);

        foreach (var userId in users)
        {
            db.ChangeTracker.Clear();
            await using var dbTx = await db.LockUserAsync(userId, ct);
            await SweepUserAsync(db, now, userId, ct);
            await db.SaveChangesAsync(ct);
            if (dbTx is not null) await dbTx.CommitAsync(ct);
        }
    }

    static async Task SweepUserAsync(AppDbContext db, DateTimeOffset now, Guid userId, CancellationToken ct)
    {
        var live = await (from r in db.GuardianRequests join t in db.Transactions on r.TransactionId equals t.Id
                          where r.ProtectedUserId == userId && (t.Status == "GUARDIAN_PENDING" || t.Status == "APPROVED" || t.Status == "SELF_CONFIRM_AVAILABLE")
                          select new { r, t }).ToListAsync(ct);

        foreach (var g in live.GroupBy(x => x.t.Id))
        {
            var tx = g.First().t;
            var req = g.OrderByDescending(x => x.r.Round).First().r;
            switch (tx.Status)
            {
                case "GUARDIAN_PENDING" when req.Status == "PENDING":
                    if (now >= req.SelfConfirmDeadline) // 24 hours since the first wait ended (BR-15): a resend does not move it
                    {
                        req.WaitExpire();
                        tx.Expire();
                    }
                    else if (now >= req.WaitUntil)
                    {
                        req.WaitExpire();
                        tx.WaitExpired();
                        db.Notify(userId, "N08", new { transactionId = tx.Id, selfConfirmDeadline = req.SelfConfirmDeadline, aiHold = tx.AiHold }, "TRANSACTION", tx.Id, tx.AiHold ? "AI_HOLD" : null);
                    }
                    else if (!req.Reminded && now >= req.RemindAt)
                    {
                        req.Reminded = true; // nobody has answered yet while it is PENDING, so every guardian is reminded once (BR-11)
                        var name = await db.Users.Where(u => u.Id == userId).Select(u => u.FullName).FirstAsync(ct);
                        await db.NotifyRequestTargetsAsync(req.Id, "N06", new { requestId = req.Id, protectedName = name, amount = tx.Amount, waitUntil = req.WaitUntil, reminder = true, aiHold = tx.AiHold }, ct, tx.AiHold ? "AI_HOLD" : null);
                    }
                    break;
                case "APPROVED" when req.ApprovalExpiresAt <= now: // BR-13
                case "SELF_CONFIRM_AVAILABLE" when req.SelfConfirmDeadline <= now: // BR-15
                    tx.Expire();
                    break;
            }
        }
    }
}
