namespace NoMorePaper.Application.Calendar;

/// <summary>
/// Writing and deleting single events. An event the calendar does not take (refused, or an answer that names no
/// problem of the whole account) is skipped and tried again at the next run; the others go on.
/// </summary>
public sealed partial class SyncCalendar
{
    /// <returns>
    /// <c>Stopped</c>: <see cref="CalendarSyncOutcome.Disconnected"/> when the run ends (disconnected or changed
    /// meanwhile), <see cref="CalendarSyncOutcome.Failed"/> when the host cannot write (logged, not yet recorded),
    /// else <c>null</c>; <c>Skipped</c>: why the calendar did not take this event, else <c>null</c>.
    /// </returns>
    private async Task<(CalendarSyncOutcome? Stopped, CalendarProblem? Skipped)> WriteAsync(
        CalendarConnection connection, CalendarCredentials credentials, CalendarWrite write, CancellationToken cancellationToken)
    {
        var accountId = connection.AccountId;
        var deadlineId = write.Event.DeadlineId;

        // A new event is remembered before it is written: should the run end in between, the next run still knows
        // it and changes or deletes it.
        if (write.Precondition.MustBeNew)
        {
            var pending = new SyncedCalendarEvent(deadlineId, client.EventAddress(connection.Calendar, deadlineId), null, CalendarEventHash.Pending);
            if (!await store.SaveEventAsync(connection, pending, clock.GetUtcNow(), cancellationToken).ConfigureAwait(false))
            {
                logger.DisconnectedDuringSync(accountId);
                return (CalendarSyncOutcome.Disconnected, null);
            }
        }

        RemoteCalendarEvent written;
        try
        {
            written = await PutAsync(connection, credentials, write, cancellationToken).ConfigureAwait(false);
        }
        catch (CalendarException exception) when (exception.Problem is CalendarProblem.Refused or CalendarProblem.Protocol or CalendarProblem.NoCalendar)
        {
            // NoCalendar: the run checks whether the calendar itself is gone.
            logger.EventSkipped(accountId, "put", exception.Problem);
            return (null, exception.Problem);
        }
        catch (InvalidOperationException exception)
            when (exception.InnerException is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            // The time zone is unknown on this host; no request was sent, and no write will work until it is fixed.
            // The event remembered before stays new: the next write must not overwrite one of that address.
            logger.HostCannotWrite(exception.InnerException.GetType().Name);
            if (write.Precondition.MustBeNew)
            {
                await store.RemoveEventAsync(accountId, deadlineId, cancellationToken).ConfigureAwait(false);
            }

            return (CalendarSyncOutcome.Failed, null);
        }

        CalendarSyncLog.Writes.Add(1, new KeyValuePair<string, object?>(CalendarSyncLog.OperationTag, "put"));
        var remembered = new SyncedCalendarEvent(deadlineId, written.Href, written.ETag, write.ContentHash);
        if (await store.SaveEventAsync(connection, remembered, clock.GetUtcNow(), cancellationToken).ConfigureAwait(false))
        {
            return (null, null);
        }

        // A new event, or any event after a disconnect (which takes the events out): nobody would ever delete it
        // from a calendar that is no longer synced. After a reconnect to another calendar, a changed one stays in the
        // old calendar like every other event there.
        // The same calendar reconnected on another host keeps its events, this one too.
        logger.DisconnectedDuringSync(accountId);
        var current = await store.GetAsync(accountId, cancellationToken).ConfigureAwait(false);
        if ((current is not null && !write.Precondition.MustBeNew)
            || (current is not null && SamePath(current.Calendar, connection.Calendar)))
        {
            return (CalendarSyncOutcome.Disconnected, null);
        }

        try
        {
            await client.DeleteAsync(credentials, written.Href, cancellationToken).ConfigureAwait(false);
            CalendarSyncLog.Writes.Add(1, new KeyValuePair<string, object?>(CalendarSyncLog.OperationTag, "delete"));
        }
        catch (CalendarException exception)
        {
            logger.EventLeftBehind(accountId, exception.Problem);
        }

        return (CalendarSyncOutcome.Disconnected, null);
    }

    private async Task<RemoteCalendarEvent> PutAsync(
        CalendarConnection connection, CalendarCredentials credentials, CalendarWrite write, CancellationToken cancellationToken)
    {
        try
        {
            return await client.PutAsync(credentials, connection.Calendar, write.Event, write.Precondition, cancellationToken).ConfigureAwait(false);
        }
        catch (CalendarException exception) when (write.Precondition != CalendarPrecondition.Always
            && (exception.Problem == CalendarProblem.Conflict || (exception.Problem == CalendarProblem.NoCalendar && !write.Precondition.MustBeNew)))
        {
            // Changed or created in the calendar meanwhile, or written before without being remembered: NoMorePaper
            // leads. A change of an event deleted on a device may come back as 404 instead of 412; should the
            // calendar itself be gone, the second write says so as well. Not into a calendar disconnected meanwhile:
            // its events are being taken out.
            if (!await StillConnectedAsync(connection, cancellationToken).ConfigureAwait(false))
            {
                throw;
            }

            logger.EventConflict(connection.AccountId);
        }

        return await client.PutAsync(credentials, connection.Calendar, write.Event, CalendarPrecondition.Always, cancellationToken).ConfigureAwait(false);
    }

    /// <returns>Why the calendar did not take the delete, else <c>null</c>; a skipped event stays remembered.</returns>
    private async Task<CalendarProblem?> DeleteAsync(
        CalendarConnection connection, CalendarCredentials credentials, SyncedCalendarEvent gone, CancellationToken cancellationToken)
    {
        try
        {
            await client.DeleteAsync(credentials, gone.Href, cancellationToken).ConfigureAwait(false);
        }
        catch (CalendarException exception) when (exception.Problem is CalendarProblem.Refused or CalendarProblem.Protocol)
        {
            logger.EventSkipped(connection.AccountId, "delete", exception.Problem);
            return exception.Problem;
        }

        // A pending event may never have been written: nothing was deleted then.
        if (gone.ContentHash != CalendarEventHash.Pending)
        {
            CalendarSyncLog.Writes.Add(1, new KeyValuePair<string, object?>(CalendarSyncLog.OperationTag, "delete"));
        }

        await store.RemoveEventAsync(connection.AccountId, gone.DeadlineId, cancellationToken).ConfigureAwait(false);
        return null;
    }
}
