namespace NoMorePaper.Worker.Supply.Readings;

/// <summary>
/// Log events of the Home Assistant fetch of the Worker (Worker 2800–2849, docs/kb/telemetrie.md): fixed words and
/// numbers only; what was stored and what failed is logged by <c>PollHaReadings</c> (Application 6228).
/// </summary>
internal static partial class HaReadingPollerLog
{
    [LoggerMessage(EventId = 2800, Level = LogLevel.Information, Message = "The Home Assistant fetch checks every {Minutes} minutes and runs once a day from {Hour}:00")]
    public static partial void PollerStarted(this ILogger logger, int minutes, int hour);

    [LoggerMessage(EventId = 2801, Level = LogLevel.Warning, Message = "The Home Assistant fetch failed ({ErrorType}); it tries again at the next check")]
    public static partial void PollFailed(this ILogger logger, string errorType);
}
