using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Security;

namespace NoMorePaper.Application.Calendar;

/// <summary>
/// Disconnects an account's iCloud calendar, the signed-in one's or, for the administrator, a member's: first every
/// event NoMorePaper wrote is taken out of it, then the connection is removed. When iCloud cannot be reached or asks
/// to slow down, the connection stays, so nothing is left behind that no one could take out (unless the caller then
/// removes the account, see <see cref="Accounts.RemoveMember"/>). An event the calendar refuses to delete, or all of
/// them when the password is refused or unreadable, stays there; the connection is removed anyway.
/// </summary>
public sealed class DisconnectCalendar(
    ICalendarClient client, ICalendarStore store, CalendarSecrets secrets, ICurrentAccount current, ILogger<DisconnectCalendar> logger)
{
    // A sync running meanwhile may still remember an event it just wrote: the events are looked for again until
    // none is left but those that could not be taken out, a few times at most.
    private const int Passes = 3;

    public async Task<CalendarDisconnectOutcome> DisconnectAsync(CancellationToken cancellationToken)
    {
        var accountId = current.Id;
        if (!await current.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            return CalendarDisconnectOutcome.AccountGone;
        }

        return await DisconnectAccountAsync(accountId, cancellationToken, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Disconnects the calendar of <paramref name="accountId"/>, whoever is signed in: for the administrator removing
    /// a member (<see cref="Accounts.RemoveMember"/>), who checked its right before. Never
    /// <see cref="CalendarDisconnectOutcome.AccountGone"/>.
    /// </summary>
    /// <param name="requests">Ends the requests to iCloud only, e.g. after a time budget: the database work of a pass is
    /// never cut off by it.</param>
    /// <exception cref="OperationCanceledException">A token was cancelled; the connection stays, and so does every event
    /// not forgotten yet (those of an unfinished pass, even when already deleted).</exception>
    internal async Task<CalendarDisconnectOutcome> DisconnectAccountAsync(Guid accountId, CancellationToken requests, CancellationToken cancellationToken)
    {
        if (await store.GetAsync(accountId, cancellationToken).ConfigureAwait(false) is not { } connection)
        {
            return CalendarDisconnectOutcome.NotConnected;
        }

        var deleted = 0;
        string? problem = null;
        CalendarCredentials? credentials = null;
        try
        {
            credentials = secrets.Read(connection.Secret);
        }
        catch (SecretUnreadableException)
        {
            problem = CalendarProblems.Secret;
        }

        // What could not be taken out stays, as remembered; an event a sync writes again meanwhile (new version) is
        // another one and is taken out too.
        var remaining = new List<SyncedCalendarEvent>();
        var takenOut = new HashSet<Guid>();
        for (var pass = 0; ; pass++)
        {
            var events = (await store.EventsAsync(accountId, cancellationToken).ConfigureAwait(false))
                .Where(calendarEvent => !remaining.Contains(calendarEvent))
                .ToList();
            if (events.Count == 0 || pass == Passes)
            {
                // After the last pass a sync keeps writing: what it remembered by now stays in the calendar (counted
                // as left); what it writes later it takes out itself once it finds the account disconnected.
                var others = await store.DisconnectIfOnlyAsync(connection, remaining, anyway: pass == Passes, cancellationToken).ConfigureAwait(false);
                if (others is null)
                {
                    // Disconnected meanwhile, or connected anew (another tab): that one stays.
                    return CalendarDisconnectOutcome.NotConnected;
                }

                if (others.Count == 0 || pass == Passes)
                {
                    // Taken out before, written again by the sync: in the calendar now.
                    takenOut.ExceptWith(others.Select(other => other.DeadlineId));
                    remaining.AddRange(others);
                    break;
                }

                continue;
            }

            // Forgotten only once the whole pass got through: a disconnect postponed or cancelled halfway keeps every
            // event remembered, so the next try finds them all (and the sync does not write them on a change alone).
            var taken = new List<SyncedCalendarEvent>();
            foreach (var calendarEvent in events)
            {
                // Without credentials iCloud would refuse every delete.
                if (credentials is null)
                {
                    remaining.Add(calendarEvent);
                    continue;
                }

                try
                {
                    await client.DeleteAsync(credentials, calendarEvent.Href, requests).ConfigureAwait(false);
                    taken.Add(calendarEvent);
                }
                catch (CalendarException exception) when (exception.Problem is CalendarProblem.Network or CalendarProblem.Throttled)
                {
                    logger.DisconnectPostponed(accountId, exception.Problem);
                    return CalendarDisconnectOutcome.Unreachable;
                }
                catch (CalendarException exception)
                {
                    problem ??= CalendarProblems.Word(exception.Problem);
                    credentials = exception.Problem == CalendarProblem.Auth ? null : credentials;
                    remaining.Add(calendarEvent);
                }
            }

            foreach (var calendarEvent in taken)
            {
                // A pending event may never have been written (the delete found nothing); one a sync wrote again
                // meanwhile stays remembered and is counted when its new version is taken out.
                var forgotten = await store.ForgetEventAsync(accountId, calendarEvent, cancellationToken).ConfigureAwait(false);
                if (forgotten)
                {
                    deleted += calendarEvent.ContentHash == CalendarEventHash.Pending ? 0 : 1;
                    takenOut.Add(calendarEvent.DeadlineId);
                }
            }
        }

        // A deadline whose event was refused, then written again by a sync and taken out, is no longer there; one
        // refused twice is one event in the calendar.
        var left = remaining
            .Where(calendarEvent => calendarEvent.ContentHash != CalendarEventHash.Pending && !takenOut.Contains(calendarEvent.DeadlineId))
            .DistinctBy(calendarEvent => calendarEvent.DeadlineId)
            .Count();
        if (problem is not null && left > 0)
        {
            logger.EventsNotTakenOut(accountId, problem);
        }

        logger.CalendarDisconnected(left > 0 ? LogLevel.Warning : LogLevel.Information, accountId, deleted, left);
        return CalendarDisconnectOutcome.Disconnected;
    }
}
