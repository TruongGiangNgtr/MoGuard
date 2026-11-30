using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Recipients;
using MoGuard.Api.Common.Time;
using MoGuard.Api.RiskEngine;

namespace MoGuard.Api.Features.Transfers;

public record Verdict(string Decision, bool RedWarning, List<string> Reasons, string Kind, string Mode, string? Familiarity,
    long ComparedAmount, long? ThresholdUnusual, long? ThresholdGuardian, string SignalsJson, string RulesJson, int? LatencyMs)
{
    public string? Hint => Decision switch
    {
        "AI_VERIFY" => "Bạn sẽ được hỏi vài câu ngắn trước khi chuyển",
        "GUARDIAN_REQUIRED" => "Giao dịch này cần người thân xác nhận theo thiết lập của bạn",
        _ => null,
    };

    public Assessment ToAssessment(Guid transactionId) => new()
    {
        TransactionId = transactionId, Kind = Kind, Mode = Mode, Decision = Decision, Familiarity = Familiarity,
        ComparedAmount = ComparedAmount, ThresholdUnusual = ThresholdUnusual, ThresholdGuardian = ThresholdGuardian,
        Signals = SignalsJson, RulesApplied = RulesJson, Reasons = JsonSerializer.Serialize(Reasons), HasRedWarning = RedWarning,
        EngineLatencyMs = LatencyMs,
    };
}

// The assessment shared by preview and submit (API Contract 3.4, 3.6). Asks the Risk Engine; if it fails or
// times out, applies the BR-28 fallback.
public class TransferService(AppDbContext db, IRiskEngineClient engine, IClock clock)
{
    static readonly string[] Decisions = ["ALLOW", "WARN", "AI_VERIFY", "GUARDIAN_REQUIRED"];
    const string SystemErrorReason = "Hệ thống kiểm tra đang bận, bạn hãy cân nhắc kỹ trước khi chuyển";

    public async Task<Verdict> AssessAsync(Guid userId, Recipient to, long amount, string? note, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var user = await db.Users.FirstAsync(u => u.Id == userId, ct);
        var s = await db.ProtectionSettings.FirstAsync(p => p.UserId == userId, ct);
        var mode = s.SafeMode == "ON" ? "SAFE" : "BASE"; // PAUSED means no guardians left: base layer (BR-21)
        var since = now.AddDays(-180);
        var history = await db.Transactions
            .Where(t => t.SenderUserId == userId && t.Type == "TRANSFER" && t.Status == "COMPLETED" && t.CompletedAt >= since)
            .Select(t => new ScoreHistoryItem(t.RecipientKey, t.Amount, t.CompletedAt!.Value, t.MarkedScamAt != null))
            .ToListAsync(ct);
        var request = new ScoreRequest(Guid.NewGuid(), mode,
            new ScoreUser(UserRules.AgeYears(user.DateOfBirth, now), (int)(now - user.AccountOpenedAt).TotalDays),
            new ScoreSettings(s.ThresholdUnusual, s.ThresholdGuardian, s.ThresholdSource, s.UsualAmountAnswer),
            new ScoreTransaction(to.Key, to.Type, amount, note, now), history, []);

        var timer = Stopwatch.StartNew();
        try
        {
            var r = await engine.ScoreAsync(request, ct);
            if (!Decisions.Contains(r.Decision)) throw new InvalidOperationException("Unknown decision from Risk Engine.");
            // BR-01: the base layer only ever shows ALLOW or WARN, whatever the engine says.
            var decision = mode == "BASE" && r.Decision is not ("ALLOW" or "WARN") ? "WARN" : r.Decision;
            return new Verdict(decision, r.RedWarning, r.Reasons.Take(2).ToList(), "FINAL", mode, r.Familiarity, r.ComparedAmount,
                s.ThresholdUnusual, s.ThresholdGuardian, JsonSerializer.Serialize(r.Signals, JsonSerializerOptions.Web),
                JsonSerializer.Serialize(r.RulesApplied), (int)timer.ElapsedMilliseconds);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return await FallbackAsync(userId, to, amount, mode, s, ct);
        }
    }

    // BR-28: WARN with the system-error reason; in safe mode a new recipient and an amount at or above the stored
    // guardian threshold still needs guardians.
    async Task<Verdict> FallbackAsync(Guid userId, Recipient to, long amount, string mode, ProtectionSetting s, CancellationToken ct)
    {
        // Same rule as the engine (Spec 5.2): only transfers completed before the last 24 hours, within the 180-day history.
        var now = clock.UtcNow;
        var isNew = !await db.Transactions.AnyAsync(t => t.SenderUserId == userId && t.Type == "TRANSFER" && t.Status == "COMPLETED"
            && t.RecipientKey == to.Key && t.CompletedAt < now.AddHours(-24) && t.CompletedAt >= now.AddDays(-180), ct);
        var guardian = mode == "SAFE" && isNew && s.ThresholdGuardian is { } g && amount >= g;
        List<string> reasons = guardian
            ? ["Người nhận mới, số tiền vượt mức cần người thân xác nhận", SystemErrorReason]
            : [SystemErrorReason];
        return new Verdict(guardian ? "GUARDIAN_REQUIRED" : "WARN", false, reasons, "FALLBACK", mode, null, amount,
            s.ThresholdUnusual, s.ThresholdGuardian, "[]", "[\"BR-28\"]", null);
    }

    // Cancels transactions and withdraws their pending guardian requests, so BR-16 does not block the next one.
    public async Task CancelAsync(IReadOnlyCollection<Transaction> txs, CancellationToken ct)
    {
        foreach (var t in txs) t.Cancel();
        var ids = txs.Select(t => t.Id).ToList();
        foreach (var r in await db.GuardianRequests.Where(r => ids.Contains(r.TransactionId) && r.Status == "PENDING").ToListAsync(ct))
            r.Status = "WITHDRAWN";
    }
}
