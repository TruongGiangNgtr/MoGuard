using MoGuard.Api.Common.Guardians;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Time;

namespace MoGuard.Api.BackgroundJobs;

// Logic must rely only on timestamps stored in the DB (wait_until, remind_at...): Render may restart the service at any time.
// The rules themselves live in GuardianTimers so the same sweep can also run before a user's own screen is read.
public class TimerJob(IServiceScopeFactory scopes, IClock clock, ILogger<TimerJob> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await GuardianTimers.SweepAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), clock, null, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                log.LogError(e, "TimerJob tick failed"); // the next tick retries from the stored timestamps
            }
        }
    }
}
