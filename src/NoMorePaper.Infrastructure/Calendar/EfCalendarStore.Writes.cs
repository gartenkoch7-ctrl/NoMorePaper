using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Calendar;

namespace NoMorePaper.Infrastructure.Calendar;

/// <summary>The writes that need plain SQL: upserts that must not race with a connect or disconnect.</summary>
public sealed partial class EfCalendarStore
{
    // Scheme and host of an address: what differs between the hosts of iCloud; the path stays.
    private const string HostPattern = "^[a-z][a-z0-9+.-]*://[^/]+";

    public async Task ConnectAsync(Guid accountId, Uri calendar, byte[] secret, DateTimeOffset at, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        ArgumentNullException.ThrowIfNull(secret);
        var url = calendar.AbsoluteUri;
        var status = nameof(CalendarSyncStatus.Ok);
        var updatedAt = at.ToUniversalTime();
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // The row first, so an event a running sync remembers meanwhile (SaveEventAsync) waits and is checked
            // against the new calendar.
            await db.Database.ExecuteSqlAsync(
                    $"SELECT 1 FROM calendar_connections WHERE account_id = {accountId} FOR NO KEY UPDATE", cancellationToken)
                .ConfigureAwait(false);

            // Events of another calendar stay there; this connection no longer knows them. The same calendar on
            // another host of iCloud (same path) keeps its events at their addresses on the new host.
            var path = calendar.AbsolutePath;
            await db.Database.ExecuteSqlAsync(
                    $"""
                    DELETE FROM calendar_events e USING calendar_connections c
                    WHERE e.account_id = c.account_id AND c.account_id = {accountId}
                      AND regexp_replace(c.calendar_url, {HostPattern}, '') <> {path}
                    """,
                    cancellationToken)
                .ConfigureAwait(false);
            await MoveEventsAsync(accountId, calendar, cancellationToken).ConfigureAwait(false);
            await db.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO calendar_connections (account_id, calendar_url, status, problem, last_sync_at, last_full_sync_at, secret, updated_at)
                    VALUES ({accountId}, {url}, {status}, NULL, NULL, NULL, {secret}, {updatedAt})
                    ON CONFLICT (account_id) DO UPDATE SET
                        last_sync_at = CASE WHEN calendar_connections.calendar_url = excluded.calendar_url THEN calendar_connections.last_sync_at END,
                        last_full_sync_at = CASE WHEN calendar_connections.calendar_url = excluded.calendar_url THEN calendar_connections.last_full_sync_at END,
                        calendar_url = excluded.calendar_url,
                        status = excluded.status,
                        problem = NULL,
                        secret = excluded.secret,
                        updated_at = excluded.updated_at
                    """,
                    cancellationToken)
                .ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<bool> MoveCalendarAsync(
        CalendarConnection basis, Uri calendar, bool keepEvents, DateTimeOffset at, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(basis);
        ArgumentNullException.ThrowIfNull(calendar);
        var url = calendar.AbsoluteUri;
        var updatedAt = at.ToUniversalTime();
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // The row first: it also keeps a reconnect from running in between.
            var moved = await Unchanged(basis)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(row => row.CalendarUrl, url)
                        .SetProperty(row => row.LastFullSyncAt, (DateTimeOffset?)null)
                        .SetProperty(row => row.UpdatedAt, updatedAt),
                    cancellationToken)
                .ConfigureAwait(false);
            if (moved == 0)
            {
                return false;
            }

            if (keepEvents)
            {
                await MoveEventsAsync(basis.AccountId, calendar, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await Events().Where(row => row.AccountId == basis.AccountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
    }

    public async Task<bool> SaveEventAsync(CalendarConnection basis, SyncedCalendarEvent calendarEvent, DateTimeOffset at, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(basis);
        ArgumentNullException.ThrowIfNull(calendarEvent);
        var accountId = basis.AccountId;
        var calendar = basis.Calendar.AbsoluteUri;
        var deadlineId = calendarEvent.DeadlineId;
        var href = calendarEvent.Href.AbsoluteUri;
        var etag = calendarEvent.ETag;
        var hash = calendarEvent.ContentHash;
        var syncedAt = at.ToUniversalTime();

        // Only while connected to the same calendar: a disconnect or reconnect meanwhile must not get an event of
        // the old calendar.
        var stored = await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO calendar_events (account_id, deadline_id, href, etag, content_hash, synced_at)
                SELECT {accountId}, {deadlineId}, {href}, {etag}::text, {hash}, {syncedAt}
                WHERE EXISTS (SELECT 1 FROM calendar_connections WHERE account_id = {accountId} AND calendar_url = {calendar} FOR SHARE)
                ON CONFLICT (account_id, deadline_id) DO UPDATE SET
                    href = excluded.href, etag = excluded.etag, content_hash = excluded.content_hash, synced_at = excluded.synced_at
                """,
                cancellationToken)
            .ConfigureAwait(false);
        return stored > 0;
    }

    public async Task<IReadOnlyList<SyncedCalendarEvent>?> DisconnectIfOnlyAsync(
        CalendarConnection basis, IReadOnlyCollection<SyncedCalendarEvent> remaining, bool anyway, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(basis);
        ArgumentNullException.ThrowIfNull(remaining);
        var accountId = basis.AccountId;
        var secret = basis.Secret;
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // The row first: SaveEventAsync (FOR SHARE) of a running sync waits until the connection is gone.
            await db.Database.ExecuteSqlAsync(
                    $"SELECT 1 FROM calendar_connections WHERE account_id = {accountId} FOR UPDATE", cancellationToken)
                .ConfigureAwait(false);
            if (!await Connections().AnyAsync(row => row.AccountId == accountId && row.Secret == secret, cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            var others = (await EventsAsync(accountId, cancellationToken).ConfigureAwait(false))
                .Where(calendarEvent => !remaining.Contains(calendarEvent))
                .ToList();
            if (others.Count > 0 && !anyway)
            {
                return others;
            }

            await DisconnectAsync(accountId, cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return others;
        }
    }

    // Every remembered event to the host of the calendar, also one a redirect left on a third host.
    private async Task MoveEventsAsync(Guid accountId, Uri calendar, CancellationToken cancellationToken)
    {
        var host = calendar.GetLeftPart(UriPartial.Authority);
        await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE calendar_events SET href = {host} || regexp_replace(href, {HostPattern}, '')
                WHERE account_id = {accountId}
                """,
                cancellationToken)
            .ConfigureAwait(false);
    }
}
