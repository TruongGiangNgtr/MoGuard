using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Notifications;
using MoGuard.Api.Common.Persistence;

namespace MoGuard.Api.Common.Guardians;

// Shared by Transfers (submit, resend, cancel), GuardianRequests and the timer job, so no feature calls another feature's service.
// The notification rows carry template code and payload; the text is built in Phase 5.
public static class GuardianRequests
{
    // One send (first or resend) to every ACTIVE guardian at once (BR-12), starting the wait (BR-11).
    // DEMO_MODE: wait 60 seconds, reminder at second 30.
    public static async Task<GuardianRequest> OpenGuardianRequestAsync(this AppDbContext db, Transaction tx, int round, DateTimeOffset now,
        bool demoMode, DateTimeOffset? selfConfirmDeadline, CancellationToken ct, string? chatSignalsSnapshot = null, string? aiSummarySnapshot = null)
    {
        var userId = tx.SenderUserId!.Value;
        var guardians = await (from l in db.GuardianLinks join u in db.Users on l.GuardianUserId equals u.Id
                               where l.ProtectedUserId == userId && l.Status == "ACTIVE"
                               orderby l.CreatedAt select new { u.Id, u.FullName }).ToListAsync(ct);
        if (guardians.Count == 0)
            throw new ApiException("INVALID_STATE", 409, "Bạn chưa có người thân đang hoạt động để gửi yêu cầu.");

        var waitMinutes = await db.ProtectionSettings.Where(p => p.UserId == userId).Select(p => p.WaitMinutes).FirstAsync(ct);
        var req = GuardianRequest.Open(tx.Id, round, userId, now, demoMode ? TimeSpan.FromSeconds(60) : TimeSpan.FromMinutes(waitMinutes), selfConfirmDeadline);
        req.AiHold = tx.AiHold;
        req.ChatSignalsSnapshot = chatSignalsSnapshot;
        req.AiSummarySnapshot = aiSummarySnapshot;
        db.GuardianRequests.Add(req);

        var protectedName = await db.Users.Where(u => u.Id == userId).Select(u => u.FullName).FirstAsync(ct);
        foreach (var g in guardians)
        {
            db.GuardianRequestTargets.Add(new GuardianRequestTarget { RequestId = req.Id, GuardianUserId = g.Id });
            db.Notify(g.Id, "N06", new { requestId = req.Id, protectedName, amount = tx.Amount, waitUntil = req.WaitUntil, reminder = false, aiHold = tx.AiHold }, "GUARDIAN_REQUEST", req.Id, tx.AiHold ? "AI_HOLD" : null);
        }
        db.Notify(userId, "N05", new { transactionId = tx.Id, requestId = req.Id, waitUntil = req.WaitUntil, guardians = guardians.Select(g => g.FullName), aiHold = tx.AiHold }, "TRANSACTION", tx.Id, tx.AiHold ? "AI_HOLD" : null);
        return req;
    }

    // The cancelled transaction's open request is withdrawn and its guardians are told (FR-GRD-11, 12). Lets BR-16 allow the next one.
    public static async Task WithdrawRequestsAsync(this AppDbContext db, IReadOnlyCollection<Transaction> txs, CancellationToken ct)
    {
        if (txs.Count == 0) return;
        var ids = txs.Select(t => t.Id).ToList();
        var open = await db.GuardianRequests.Where(r => ids.Contains(r.TransactionId) && (r.Status == "PENDING" || r.Status == "APPROVED")).ToListAsync(ct);
        foreach (var r in open)
        {
            var tx = txs.First(t => t.Id == r.TransactionId);
            if (r.Status == "PENDING") r.Withdraw();
            var name = await db.Users.Where(u => u.Id == r.ProtectedUserId).Select(u => u.FullName).FirstAsync(ct);
            await db.NotifyRequestTargetsAsync(r.Id, "N15", new { requestId = r.Id, protectedName = name, amount = tx.Amount }, ct);
        }
    }

    public static async Task NotifyRequestTargetsAsync(this AppDbContext db, Guid requestId, string templateCode, object payload, CancellationToken ct, string? variant = null)
    {
        var guardianIds = await db.GuardianRequestTargets.Where(t => t.RequestId == requestId).Select(t => t.GuardianUserId).ToListAsync(ct);
        foreach (var id in guardianIds) db.Notify(id, templateCode, payload, "GUARDIAN_REQUEST", requestId, variant); // the action opens the request (N09, N14, N15 too)
    }

    // The sender's view of one request: who it went to and whether they have seen it (API Contract 3.6, 3.8).
    public static async Task<object> RequestViewAsync(this AppDbContext db, GuardianRequest r, CancellationToken ct)
    {
        var labels = (await db.GuardianLinks.Where(l => l.ProtectedUserId == r.ProtectedUserId).OrderBy(l => l.CreatedAt)
            .Select(l => new { l.GuardianUserId, l.RelationLabel }).ToListAsync(ct))
            .GroupBy(l => l.GuardianUserId).ToDictionary(g => g.Key, g => g.Last().RelationLabel);
        var targets = (await (from t in db.GuardianRequestTargets join u in db.Users on t.GuardianUserId equals u.Id
                              where t.RequestId == r.Id orderby t.CreatedAt, u.FullName
                              select new { u.Id, name = u.FullName, t.DeliveryStatus, seen = t.SeenAt != null }).ToListAsync(ct))
            .Select(t => new { t.name, relationLabel = labels.GetValueOrDefault(t.Id), deliveryStatus = t.DeliveryStatus, t.seen }).ToList();
        var decidedBy = r.DecidedBy is { } d ? await db.Users.Where(u => u.Id == d).Select(u => u.FullName).FirstOrDefaultAsync(ct) : null;
        return new
        {
            requestId = r.Id, round = r.Round, status = r.Status, waitUntil = r.WaitUntil, decidedBy,
            approvalExpiresAt = r.ApprovalExpiresAt, selfConfirmDeadline = r.SelfConfirmDeadline, targets,
        };
    }

    public static Task<GuardianRequest?> LatestRequestAsync(this AppDbContext db, Guid transactionId, CancellationToken ct) =>
        db.GuardianRequests.Where(r => r.TransactionId == transactionId).OrderByDescending(r => r.Round).FirstOrDefaultAsync(ct);
}
