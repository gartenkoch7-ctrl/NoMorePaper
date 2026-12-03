using System.Diagnostics.Metrics;
using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Telemetry;

namespace NoMorePaper.Application.Calendar;

/// <summary>
/// Log events and instruments of the calendar sync (Application 5900–5913, docs/kb/telemetrie.md). Account ids,
/// counts, durations, statuses and problem words only: never the Apple ID, a password, an address or a title.
/// </summary>
internal static partial class CalendarSyncLog
{
    /// <summary>Tag on <see cref="Writes"/>: <c>put</c> or <c>delete</c>.</summary>
    public const string OperationTag = "nomorepaper.calendar.operation";

    /// <summary>Tag on <see cref="Failed"/>: <see cref="CalendarProblems.MetricClass"/>.</summary>
    public const string ProblemTag = "nomorepaper.calendar.problem";

    public static readonly Counter<long> Writes = ApplicationTelemetry.Meter.CreateCounter<long>(
        "nomorepaper.calendar.writes", description: "Events written into or deleted from the accounts' calendars");

    public static readonly Counter<long> Failed = ApplicationTelemetry.Meter.CreateCounter<long>(
        "nomorepaper.calendar.failed", description: "Calendar syncs of an account that failed; problem auth, throttled, protocol, network or internal");

    [LoggerMessage(EventId = 5900, Level = LogLevel.Debug, Message = "Syncing the calendar of account {AccountId} (comparing versions: {Full})")]
    public static partial void SyncStarted(this ILogger logger, Guid accountId, bool full);

    /// <param name="level">Information when something changed, else Debug: the sync runs every 5 minutes.</param>
    [LoggerMessage(EventId = 5901, Message = "Calendar of account {AccountId} synced: {Written} written, {Deleted} deleted, {Unchanged} unchanged after {ElapsedMs} ms")]
    public static partial void Synced(this ILogger logger, LogLevel level, Guid accountId, int written, int deleted, int unchanged, long elapsedMs);

    [LoggerMessage(EventId = 5902, Level = LogLevel.Debug, Message = "Calendar of account {AccountId} not synced: status {Status}")]
    public static partial void SyncWaiting(this ILogger logger, Guid accountId, CalendarSyncStatus status);

    [LoggerMessage(EventId = 5903, Level = LogLevel.Warning, Message = "Calendar sync of account {AccountId} failed ({Problem}); status now {Status}")]
    public static partial void SyncFailed(this ILogger logger, Guid accountId, string problem, CalendarSyncStatus status);

    [LoggerMessage(EventId = 5904, Level = LogLevel.Warning, Message = "The calendar credentials of account {AccountId} cannot be read; they have to be entered again")]
    public static partial void SecretUnreadable(this ILogger logger, Guid accountId);

    [LoggerMessage(EventId = 5905, Level = LogLevel.Error, Message = "This host cannot write calendar events ({ExceptionType}); check NoMorePaper:TimeZone and the time zone data, then restart the Worker")]
    public static partial void HostCannotWrite(this ILogger logger, string exceptionType);

    [LoggerMessage(EventId = 5906, Level = LogLevel.Information, Message = "The calendar of account {AccountId} was found at a new address; its events are written again")]
    public static partial void CalendarMoved(this ILogger logger, Guid accountId);

    [LoggerMessage(EventId = 5907, Level = LogLevel.Information, Message = "The calendar of account {AccountId} was disconnected or changed during the sync; the event is not kept there")]
    public static partial void DisconnectedDuringSync(this ILogger logger, Guid accountId);

    [LoggerMessage(EventId = 5908, Level = LogLevel.Debug, Message = "An event of account {AccountId} was not as expected in the calendar; it is written over")]
    public static partial void EventConflict(this ILogger logger, Guid accountId);

    [LoggerMessage(EventId = 5909, Level = LogLevel.Debug, Message = "Calendar sync of {Accounts} accounts done: {Synced} synced, {Failed} failed, after {ElapsedMs} ms")]
    public static partial void AllSynced(this ILogger logger, int accounts, int synced, int failed, long elapsedMs);

    [LoggerMessage(EventId = 5910, Level = LogLevel.Error, Message = "Calendar sync of account {AccountId} broke off ({ExceptionType}); the other accounts go on")]
    public static partial void AccountSyncBroke(this ILogger logger, Guid accountId, string exceptionType);

    [LoggerMessage(EventId = 5911, Level = LogLevel.Information, Message = "The daily comparison found {Count} events of account {AccountId} missing or changed in the calendar")]
    public static partial void ChangedInCalendar(this ILogger logger, int count, Guid accountId);

    [LoggerMessage(EventId = 5912, Level = LogLevel.Debug, Message = "The calendar of account {AccountId} did not take an event ({Operation}, {Problem}); the others go on, it is tried again at the next run")]
    public static partial void EventSkipped(this ILogger logger, Guid accountId, string operation, CalendarProblem problem);

    [LoggerMessage(EventId = 5913, Level = LogLevel.Warning, Message = "An event written while account {AccountId} disconnected could not be deleted again ({Problem}); it stays in that calendar")]
    public static partial void EventLeftBehind(this ILogger logger, Guid accountId, CalendarProblem problem);
}
