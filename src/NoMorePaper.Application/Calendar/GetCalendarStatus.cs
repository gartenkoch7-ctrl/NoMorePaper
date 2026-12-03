using NoMorePaper.Application.Accounts;

namespace NoMorePaper.Application.Calendar;

/// <summary>The signed-in account's iCloud calendar for the settings.</summary>
public sealed class GetCalendarStatus(ICalendarStore store, ICurrentAccount current)
{
    /// <returns>The connected calendar, or <c>null</c> when none is connected.</returns>
    public async Task<CalendarState?> GetAsync(CancellationToken cancellationToken)
    {
        var accountId = current.Id;
        if (await store.GetAsync(accountId, cancellationToken).ConfigureAwait(false) is not { } connection)
        {
            return null;
        }

        var count = await store.CountEventsAsync(accountId, cancellationToken).ConfigureAwait(false);
        return new CalendarState(connection.Status, connection.LastSyncAt, count);
    }
}
