using MoGuard.Api.Common.Guardians;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Protection;
using MoGuard.Api.Common.Time;

namespace MoGuard.Api.BackgroundJobs;

// Logic must rely only on timestamps stored in the DB (wait_until, remind_at...): Render may restart the service at any time.
// The rules themselves live in GuardianTimers so the same sweep can also run before a user's own screen is read.
public class TimerJob(IServiceScopeFactory scopes, IClock clock, ILogger<TimerJob> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        var nextRecalc = clock.UtcNow.AddMinutes(1); // the monthly thresholds are checked every 10 minutes, not every tick
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await GuardianTimers.SweepAsync(db, clock, null, ct);
                await ChangeRequests.SweepChangeRequestsAsync(db, clock.UtcNow, null, ct); // BR-19: 48 hours
                if (clock.UtcNow >= nextRecalc)
                {
                    nextRecalc = clock.UtcNow.AddMinutes(10);
                    await scope.ServiceProvider.GetRequiredService<MoGuard.Api.Features.Protection.ProtectionService>().RecalculateDueAsync(ct);
                }
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                log.LogError(e, "TimerJob tick failed"); // the next tick retries from the stored timestamps
            }
        }
    }
}
