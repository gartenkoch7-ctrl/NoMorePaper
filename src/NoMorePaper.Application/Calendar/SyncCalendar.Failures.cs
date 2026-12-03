namespace NoMorePaper.Application.Calendar;

/// <summary>What a failed run leaves on the connection, and the search for a calendar that is gone.</summary>
public sealed partial class SyncCalendar
{
    private async Task<CalendarSyncOutcome> FailedAsync(
        CalendarConnection connection, CalendarCredentials credentials, CalendarProblem problem, CancellationToken cancellationToken)
    {
        if (problem == CalendarProblem.NoCalendar)
        {
            (connection, problem) = await FindAgainAsync(connection, credentials, cancellationToken).ConfigureAwait(false);
        }

        var record = CalendarSyncRecord.Failure(CalendarProblems.StatusAfter(problem), CalendarProblems.Word(problem), clock.GetUtcNow());
        return await FailAsync(connection, record, CalendarProblems.MetricClass(problem), cancellationToken).ConfigureAwait(false);
    }

    // The calendar was deleted on the iPhone or moved: found by its name (or made anew), it gets every event again
    // at the next run.
    /// <returns>The connection as it is now, and the problem to record: a refused password or a request to slow down
    /// during the search counts more than the missing calendar.</returns>
    private async Task<(CalendarConnection Connection, CalendarProblem Problem)> FindAgainAsync(
        CalendarConnection connection, CalendarCredentials credentials, CancellationToken cancellationToken)
    {
        // Discovery may create a calendar: not for a connection that was removed or changed meanwhile.
        if (!await StillConnectedAsync(connection, cancellationToken).ConfigureAwait(false))
        {
            return (connection, CalendarProblem.NoCalendar);
        }

        try
        {
            var found = await client.DiscoverAsync(credentials, cancellationToken).ConfigureAwait(false);
            if (found == connection.Calendar)
            {
                return (connection, CalendarProblem.NoCalendar);
            }

            // The same calendar on another host of iCloud keeps its events, at their addresses on the new host; the
            // next run, a full one, compares them there.
            // Else the old events are forgotten with the move: should the old calendar still be there after all (a
            // second one of the name, a passing failure), they are taken out of it first, as far as it answers.
            var samePath = SamePath(found, connection.Calendar);

            // A reconnect during the search may have brought the old calendar back: its events stay.
            if (!samePath && !await StillConnectedAsync(connection, cancellationToken).ConfigureAwait(false))
            {
                return (connection, CalendarProblem.NoCalendar);
            }

            foreach (var old in samePath ? [] : await store.EventsAsync(connection.AccountId, cancellationToken).ConfigureAwait(false))
            {
                await DeleteAsync(connection, credentials, old, cancellationToken).ConfigureAwait(false);
            }

            if (await store.MoveCalendarAsync(connection, found, samePath, clock.GetUtcNow(), cancellationToken).ConfigureAwait(false))
            {
                logger.CalendarMoved(connection.AccountId);
                return (connection with { Calendar = found }, CalendarProblem.NoCalendar);
            }
        }
        catch (CalendarException exception) when (exception.Problem != CalendarProblem.NoCalendar)
        {
            return (connection, exception.Problem);
        }
        catch (CalendarException)
        {
            // Neither found nor made; the status says the sync fails and the next run tries again.
        }

        return (connection, CalendarProblem.NoCalendar);
    }

    // The same calendar on another host of iCloud: the path is what stays.
    private static bool SamePath(Uri one, Uri other) =>
        string.Equals(Uri.UnescapeDataString(one.AbsolutePath), Uri.UnescapeDataString(other.AbsolutePath), StringComparison.Ordinal);

    /// <returns>Whether the account is still connected as the run read it (same calendar and credentials).</returns>
    private async Task<bool> StillConnectedAsync(CalendarConnection connection, CancellationToken cancellationToken) =>
        await store.GetAsync(connection.AccountId, cancellationToken).ConfigureAwait(false) is { } current
        && current.Calendar == connection.Calendar
        && current.Secret.AsSpan().SequenceEqual(connection.Secret);

    private async Task RecordBrokenAsync(CalendarConnection connection, CancellationToken cancellationToken)
    {
        try
        {
            var record = CalendarSyncRecord.Failure(CalendarSyncStatus.Failing, CalendarProblems.Internal, clock.GetUtcNow());
            if (await store.RecordAsync(connection, record, cancellationToken).ConfigureAwait(false))
            {
                CalendarSyncLog.Failed.Add(1, new KeyValuePair<string, object?>(CalendarSyncLog.ProblemTag, CalendarProblems.Internal));
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Most likely the store is what broke; the log of the broken run tells (5910).
        }
    }

    /// <returns><see cref="CalendarSyncOutcome.Failed"/>, or <see cref="CalendarSyncOutcome.Disconnected"/> when the
    /// connection was removed or changed meanwhile and the failure no longer counts.</returns>
    private async Task<CalendarSyncOutcome> FailAsync(CalendarConnection connection, CalendarSyncRecord record, string metricClass, CancellationToken cancellationToken)
    {
        if (!await store.RecordAsync(connection, record, cancellationToken).ConfigureAwait(false))
        {
            logger.DisconnectedDuringSync(connection.AccountId);
            return CalendarSyncOutcome.Disconnected;
        }

        CalendarSyncLog.Failed.Add(1, new KeyValuePair<string, object?>(CalendarSyncLog.ProblemTag, metricClass));
        logger.SyncFailed(connection.AccountId, record.Problem ?? string.Empty, record.Status);
        return CalendarSyncOutcome.Failed;
    }
}
