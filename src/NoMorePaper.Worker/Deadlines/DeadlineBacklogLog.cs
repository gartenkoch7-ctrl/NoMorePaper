namespace NoMorePaper.Worker.Deadlines;

/// <summary>
/// Log events of the deadline backlog start (Worker 2750–2769, docs/kb/telemetrie.md); the stage itself logs in
/// <c>Application/Deadlines/DeadlineStageLog</c>. Only counts, delays and exception types.
/// </summary>
internal static partial class DeadlineBacklogLog
{
    [LoggerMessage(EventId = 2750, Level = LogLevel.Information, Message = "Queued the deadline stage for {Count} documents of the backlog")]
    public static partial void DeadlineBacklogQueued(this ILogger logger, int count);

    [LoggerMessage(EventId = 2751, Level = LogLevel.Warning, Message = "Could not queue the deadline backlog ({ErrorType}); next try in {DelaySeconds} s")]
    public static partial void DeadlineBacklogNotQueued(this ILogger logger, string errorType, int delaySeconds);
}
