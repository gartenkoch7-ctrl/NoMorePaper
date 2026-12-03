using Microsoft.Extensions.Logging;

namespace NoMorePaper.Application.Calendar;

/// <summary>
/// One sync run of the Worker (ADR-0028): every connected calendar in turn (<see cref="SyncCalendar"/>). An account
/// whose sync breaks off (e.g. the database fails) is logged and skipped; the others go on.
/// </summary>
public sealed class SyncAllCalendars(ICalendarStore store, SyncCalendar sync, TimeProvider clock, ILogger<SyncAllCalendars> logger)
{
    /// <returns>How many accounts were synced and how many failed or broke off.</returns>
    /// <exception cref="OperationCanceledException">The Worker is stopping.</exception>
    public async Task<(int Synced, int Failed)> SyncAllAsync(CancellationToken cancellationToken)
    {
        var started = clock.GetTimestamp();
        var accounts = await store.ConnectedAccountsAsync(cancellationToken).ConfigureAwait(false);
        var synced = 0;
        var failed = 0;
        foreach (var accountId in accounts)
        {
            try
            {
                switch (await sync.SyncAsync(accountId, cancellationToken).ConfigureAwait(false))
                {
                    case CalendarSyncOutcome.Synced:
                        synced++;
                        break;
                    case CalendarSyncOutcome.Failed:
                        failed++;
                        break;
                }
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.AccountSyncBroke(accountId, exception.GetType().Name);
                failed++;
            }
        }

        var elapsedMs = (long)clock.GetElapsedTime(started).TotalMilliseconds;
        logger.AllSynced(accounts.Count, synced, failed, elapsedMs);
        return (synced, failed);
    }
}
