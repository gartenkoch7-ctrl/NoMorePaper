using NoMorePaper.Application.Supply.Readings.HomeAssistant;

namespace NoMorePaper.Worker.Supply.Readings;

/// <summary>
/// The Home Assistant fetch of the Worker (ADR-0029, way 2): once a day, from <see cref="PollHour"/> on, it stores the
/// current value of every assigned sensor as the day's value (<see cref="PollHaReadings"/>). The late hour makes it "the
/// last value of the day"; a restart the same evening fetches again, which only replaces the value. A failed run is
/// logged and tried again at the next check; it never stops the host.
/// </summary>
internal sealed class HaReadingPoller(IServiceScopeFactory scopes, TimeProvider time, ILogger<HaReadingPoller> logger) : BackgroundService
{
    /// <summary>From this local hour on the day's value is fetched.</summary>
    public const int PollHour = 23;

    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    private DateOnly? _lastDay;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.PollerStarted((int)Interval.TotalMinutes, PollHour);
        using var timer = new PeriodicTimer(Interval, time);
        try
        {
            do
            {
                await RunOnceAsync(stoppingToken).ConfigureAwait(false);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Stopping.
        }
    }

    /// <summary>One check: fetches when it is time and today's fetch has not run yet.</summary>
    /// <returns>Whether a fetch ran through.</returns>
    /// <exception cref="OperationCanceledException">The Worker is stopping.</exception>
    internal async Task<bool> RunOnceAsync(CancellationToken stoppingToken)
    {
        var now = time.GetLocalNow();
        var day = DateOnly.FromDateTime(now.DateTime);
        if (now.Hour < PollHour || _lastDay == day)
        {
            return false;
        }

        try
        {
            var scope = scopes.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                await scope.ServiceProvider.GetRequiredService<PollHaReadings>().RunAsync(day, stoppingToken).ConfigureAwait(false);
            }

            _lastDay = day;
            return true;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // E.g. the database is not reachable yet; the next check tries again.
            logger.PollFailed(exception.GetType().Name);
            return false;
        }
    }
}
