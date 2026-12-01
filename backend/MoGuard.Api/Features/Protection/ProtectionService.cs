using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Notifications;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Time;
using MoGuard.Api.RiskEngine;

namespace MoGuard.Api.Features.Protection;

// Asks the Risk Engine for suggested thresholds (API Contract 5.2). Null when the engine is unavailable:
// the caller keeps the current thresholds and tries again next time (API Contract 1.2).
public class ProtectionService(AppDbContext db, IRiskEngineClient engine, IClock clock)
{
    public async Task<ThresholdsResponse?> SuggestAsync(Guid userId, long? usualAmountAnswer, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var user = await db.Users.FirstAsync(u => u.Id == userId, ct);
        var history = await db.ScoreHistoryAsync(userId, now, ct);
        try
        {
            return await engine.SuggestThresholdsAsync(
                new ThresholdsRequest(new ScoreUser(UserRules.AgeYears(user.DateOfBirth, now), (int)(now - user.AccountOpenedAt).TotalDays), history, usualAmountAnswer), ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }

    // BR-24: once a month the thresholds are asked again from the last 180 days. A rise is capped at 20% over the current value, a fall is free.
    // The engine failing keeps the current thresholds and the next run tries again (API Contract 1.2). Each user runs under the money lock.
    public async Task RecalculateDueAsync(CancellationToken ct)
    {
        var cutoff = clock.UtcNow.AddMonths(-1);
        var due = await db.ProtectionSettings.Where(s => (s.ThresholdsRecalculatedAt ?? s.CreatedAt) <= cutoff).Select(s => s.UserId).ToListAsync(ct);
        foreach (var userId in due)
        {
            db.ChangeTracker.Clear();
            var settings = await db.ProtectionSettings.FirstAsync(s => s.UserId == userId, ct);
            var suggestion = await SuggestAsync(userId, settings.UsualAmountAnswer, ct);
            if (suggestion is null) continue;
            await using var dbTx = await db.LockUserAsync(userId, ct);
            var s = await db.ProtectionSettings.FirstAsync(x => x.UserId == userId, ct);
            var now = clock.UtcNow;
            var unusual = Capped(s.ThresholdUnusual, suggestion.ThresholdUnusual);
            var guardian = Capped(s.ThresholdGuardian, suggestion.ThresholdGuardian);
            if (unusual < guardian && (unusual != s.ThresholdUnusual || guardian != s.ThresholdGuardian))
            {
                var before = s.ThresholdGuardian;
                s.ThresholdUnusual = unusual;
                s.ThresholdGuardian = guardian;
                s.ThresholdSource = suggestion.Source;
                db.ThresholdHistory.Add(new ThresholdHistory { UserId = userId, ThresholdUnusual = unusual, ThresholdGuardian = guardian, Source = "MONTHLY_AI" });
                if (s.SafeMode == "ON" && before is { } from && from != guardian) db.Notify(userId, "N12", new { from, to = guardian });
            }
            s.ThresholdsRecalculatedAt = now;
            s.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            if (dbTx is not null) await dbTx.CommitAsync(ct);
        }
    }

    static long Capped(long? current, long suggested) => current is { } c ? Math.Min(suggested, (long)Math.Floor(c * 1.2)) : suggested;
}
