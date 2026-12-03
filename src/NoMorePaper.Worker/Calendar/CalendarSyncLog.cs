namespace NoMorePaper.Worker.Calendar;

/// <summary>
/// Log events of the calendar sync service (Worker 2700–2749, docs/kb/telemetrie.md). Counts, durations and
/// exception types only; the sync of each account logs in Application (5900–5913).
/// </summary>
internal static partial class CalendarSyncLog
{
    [LoggerMessage(EventId = 2700, Level = LogLevel.Information, Message = "Calendar sync started, running every {IntervalMinutes} min")]
    public static partial void SyncServiceStarted(this ILogger logger, int intervalMinutes);

    [LoggerMessage(EventId = 2702, Level = LogLevel.Error, Message = "Calendar sync run failed ({ExceptionType}); it runs again at its next time")]
    public static partial void SyncRunFailed(this ILogger logger, string exceptionType);
}
