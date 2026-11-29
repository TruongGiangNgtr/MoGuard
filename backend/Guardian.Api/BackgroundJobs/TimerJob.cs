namespace Guardian.Api.BackgroundJobs;

// Logic must rely only on timestamps stored in the DB (wait_until, remind_at...).
public class TimerJob(ILogger<TimerJob> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(ct))
            log.LogInformation("TimerJob tick");
    }
}
