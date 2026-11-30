using Microsoft.EntityFrameworkCore;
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
}
