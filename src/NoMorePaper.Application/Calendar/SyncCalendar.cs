using System.Diagnostics;
using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Links;
using NoMorePaper.Application.Security;
using NoMorePaper.Application.Telemetry;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Calendar;

/// <summary>
/// Syncs one account's iCloud calendar (ADR-0012, ADR-0028 "Abgleich"): the deadlines that belong there by
/// <see cref="DeadlineEligibility"/> are written, changed ones written again, the rest deleted
/// (<see cref="CalendarSyncPlan"/>). Once a day it also compares the versions in the calendar. A refused password
/// stops the sync until a new one is entered; a request to slow down pauses it for <see cref="ThrottlePause"/>;
/// an event the calendar refuses is skipped; any other failure is tried again at the next run. What was done
/// before a failure stays done. Every change of the connection is made only while it is still the one the run
/// read, so a reconnect meanwhile wins.
/// </summary>
public sealed partial class SyncCalendar(
    ICalendarStore store, ICalendarClient client, CalendarSecrets secrets, IAppLinks links, TimeProvider clock, ILogger<SyncCalendar> logger)
{
    /// <summary>How long the sync waits after iCloud asked to slow down (HTTP 429/503).</summary>
    public static readonly TimeSpan ThrottlePause = TimeSpan.FromMinutes(30);

    /// <summary>How often the versions of all events are compared with the calendar.</summary>
    public static readonly TimeSpan FullSyncInterval = TimeSpan.FromHours(24);

    public async Task<CalendarSyncOutcome> SyncAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (await store.GetAsync(accountId, cancellationToken).ConfigureAwait(false) is not { } connection)
        {
            return CalendarSyncOutcome.NotConnected;
        }

        var now = clock.GetUtcNow();
        if (connection.Status == CalendarSyncStatus.AuthFailed
            || (connection.Status == CalendarSyncStatus.Throttled && now < connection.UpdatedAt + ThrottlePause))
        {
            logger.SyncWaiting(accountId, connection.Status);
            return CalendarSyncOutcome.Waiting;
        }

        CalendarCredentials credentials;
        try
        {
            credentials = secrets.Read(connection.Secret);
        }
        catch (SecretUnreadableException)
        {
            logger.SecretUnreadable(accountId);
            return await FailAsync(connection, CalendarSyncRecord.Failure(CalendarSyncStatus.AuthFailed, CalendarProblems.Secret, now), "auth", cancellationToken)
                .ConfigureAwait(false);
        }

        var full = connection.LastFullSyncAt is not { } last || now - last >= FullSyncInterval;
        using var activity = ApplicationTelemetry.Source.StartActivity("nomorepaper.calendar.sync");
        activity?.SetTag("nomorepaper.calendar.full", full);
        logger.SyncStarted(accountId, full);
        try
        {
            CalendarSyncOutcome outcome;
            try
            {
                outcome = await RunAsync(connection, credentials, full, cancellationToken).ConfigureAwait(false);
            }
            catch (CalendarException exception)
            {
                outcome = await FailedAsync(connection, credentials, exception.Problem, cancellationToken).ConfigureAwait(false);
            }

            if (outcome == CalendarSyncOutcome.Failed)
            {
                activity?.SetStatus(ActivityStatusCode.Error);
            }

            return outcome;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Broken off (SyncAllCalendars logs it): the account should still see that its calendar is not kept.
            activity?.SetStatus(ActivityStatusCode.Error);
            await RecordBrokenAsync(connection, cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    private async Task<CalendarSyncOutcome> RunAsync(CalendarConnection connection, CalendarCredentials credentials, bool full, CancellationToken cancellationToken)
    {
        var accountId = connection.AccountId;
        var started = clock.GetTimestamp();
        var wanted = await WantedAsync(accountId, cancellationToken).ConfigureAwait(false);
        var written = await store.EventsAsync(accountId, cancellationToken).ConfigureAwait(false);
        CalendarProblem? skipped = null;
        IReadOnlyList<RemoteCalendarEvent>? remote = null;
        if (full)
        {
            try
            {
                remote = await client.ListEtagsAsync(credentials, connection.Calendar, cancellationToken).ConfigureAwait(false);
            }
            catch (CalendarException exception) when (exception.Problem is CalendarProblem.Refused or CalendarProblem.Protocol)
            {
                // The comparison stays due (a partial run); writes and deletes go on without it.
                logger.EventSkipped(accountId, "report", exception.Problem);
                skipped = exception.Problem;
            }
        }

        var plan = CalendarSyncPlan.Make(wanted, written, remote, client.EventFormat);
        if (plan.Repairs > 0)
        {
            logger.ChangedInCalendar(plan.Repairs, accountId);
        }

        var hostCannotWrite = false;
        var calendarAnswers = remote is not null;
        var (puts, deletes) = (0, 0);
        foreach (var write in plan.Writes)
        {
            var (stopped, problem) = await WriteAsync(connection, credentials, write, cancellationToken).ConfigureAwait(false);
            if (stopped == CalendarSyncOutcome.Failed)
            {
                // No write works on this host, but deleting needs no time zone.
                hostCannotWrite = true;
                break;
            }

            if (stopped is { } outcome)
            {
                return outcome;
            }

            if (problem == CalendarProblem.NoCalendar)
            {
                // A 404 or 409 for one event: once per run the calendar is asked whether it is still there. If it is
                // gone, the list fails with NoCalendar too and the run searches it; else only this event failed.
                if (!calendarAnswers)
                {
                    calendarAnswers = true;
                    try
                    {
                        await client.ListEtagsAsync(credentials, connection.Calendar, cancellationToken).ConfigureAwait(false);
                    }
                    catch (CalendarException exception) when (exception.Problem is CalendarProblem.Refused or CalendarProblem.Protocol)
                    {
                        // No list, as with the daily comparison: the calendar answers, so only this event is skipped.
                        logger.EventSkipped(accountId, "report", exception.Problem);
                    }
                }

                problem = CalendarProblem.Protocol;
            }

            puts += problem is null ? 1 : 0;
            skipped ??= problem;
        }

        // Writes notice a disconnect when they remember the event; deletes would go on in a calendar no longer synced.
        if (plan.Deletes.Count > 0 && !await StillConnectedAsync(connection, cancellationToken).ConfigureAwait(false))
        {
            logger.DisconnectedDuringSync(accountId);
            return CalendarSyncOutcome.Disconnected;
        }

        foreach (var gone in plan.Deletes)
        {
            var problem = await DeleteAsync(connection, credentials, gone, cancellationToken).ConfigureAwait(false);
            deletes += problem is null && gone.ContentHash != CalendarEventHash.Pending ? 1 : 0;
            skipped ??= problem;
        }

        var now = clock.GetUtcNow();
        if (hostCannotWrite)
        {
            return await FailAsync(connection, CalendarSyncRecord.Failure(CalendarSyncStatus.Failing, CalendarProblems.Host, now), "protocol", cancellationToken)
                .ConfigureAwait(false);
        }

        var elapsedMs = (long)clock.GetElapsedTime(started).TotalMilliseconds;
        var level = puts + deletes > 0 ? LogLevel.Information : LogLevel.Debug;
        logger.Synced(level, accountId, puts, deletes, wanted.Count - plan.Writes.Count, elapsedMs);
        if (skipped is { } why)
        {
            // The rest went through; the skipped events are tried again at the next run.
            return await FailAsync(connection, CalendarSyncRecord.Partial(CalendarProblems.Word(why), now), CalendarProblems.MetricClass(why), cancellationToken)
                .ConfigureAwait(false);
        }

        if (!await store.RecordAsync(connection, CalendarSyncRecord.Success(now, full), cancellationToken).ConfigureAwait(false))
        {
            logger.DisconnectedDuringSync(accountId);
            return CalendarSyncOutcome.Disconnected;
        }

        return CalendarSyncOutcome.Synced;
    }

    // What belongs in the calendar today, by the same rule as Home Assistant's reminders.
    private async Task<List<CalendarEvent>> WantedAsync(Guid accountId, CancellationToken cancellationToken)
    {
        // The server's local day; the container's time zone decides, as in ListIntegrationDeadlines.
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var settings = DeadlineDefaults.Complete(await store.KindSettingsAsync(accountId, cancellationToken).ConfigureAwait(false))
            .ToDictionary(setting => setting.Kind);
        var candidates = await store.CandidatesAsync(accountId, cancellationToken).ConfigureAwait(false);
        return [.. candidates
            .Where(candidate => DeadlineEligibility.For(candidate.Deadline, documentVisible: true, settings[candidate.Deadline.Kind], today) is not null)
            .Select(candidate => ToEvent(candidate, settings[candidate.Deadline.Kind]))];
    }

    private CalendarEvent ToEvent(CalendarCandidate candidate, DeadlineKindSetting setting)
    {
        var deadline = candidate.Deadline;
        return new CalendarEvent(
            deadline.Id,
            DeadlineTitle.For(deadline.Kind, candidate.Correspondent),
            links.Document(deadline.DocumentId),
            deadline.DueDate,
            deadline.DueTime,
            setting.LeadDays,
            deadline.ChangedAt);
    }
}
