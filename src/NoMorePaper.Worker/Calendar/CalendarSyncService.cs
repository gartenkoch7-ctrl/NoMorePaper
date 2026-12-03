using NoMorePaper.Application.Calendar;

namespace NoMorePaper.Worker.Calendar;

/// <summary>
/// The calendar sync of the Worker (ADR-0028): at start and then every <see cref="Interval"/> syncs every connected
/// calendar (<see cref="SyncAllCalendars"/>) in a scope of its own; once a day per account the sync also compares
/// the versions in the calendar. A failed run is logged and tried again at the next time; it never stops the host.
/// </summary>
internal sealed class CalendarSyncService(IServiceScopeFactory scopes, TimeProvider time, ILogger<CalendarSyncService> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.SyncServiceStarted((int)Interval.TotalMinutes);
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

    /// <summary>One run over all connected calendars.</summary>
    /// <returns>Synced and failed accounts, or <c>null</c> when the run itself failed.</returns>
    /// <exception cref="OperationCanceledException">The Worker is stopping.</exception>
    internal async Task<(int Synced, int Failed)?> RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            // A run that goes through is logged by SyncAllCalendars (5909).
            var scope = scopes.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                return await scope.ServiceProvider.GetRequiredService<SyncAllCalendars>().SyncAllAsync(stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // E.g. the database is not reachable yet; the next run tries again.
            logger.SyncRunFailed(exception.GetType().Name);
            return null;
        }
    }
}
