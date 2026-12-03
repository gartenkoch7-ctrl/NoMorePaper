using NoMorePaper.Application.Classification;

namespace NoMorePaper.Server.Deadlines;

/// <summary>
/// Log events of the deadlines API (Server 1800–1810, docs/kb/telemetrie.md). Ids, fixed words, outcomes and
/// counts only: never what is to be done, dates, amounts or titles.
/// </summary>
internal static partial class DeadlinesLog
{
    [LoggerMessage(EventId = 1800, Level = LogLevel.Debug, Message = "Deadlines listed ({Scope}) with {Count} entries")]
    public static partial void DeadlinesListed(this ILogger logger, string scope, int count);

    [LoggerMessage(EventId = 1801, Level = LogLevel.Information, Message = "Deadline request {Action} on {Id} answered {Outcome}")]
    public static partial void DeadlineAnswered(this ILogger logger, string action, Guid id, ChangeOutcome outcome);

    [LoggerMessage(EventId = 1802, Level = LogLevel.Information, Message = "Deadline kind settings request {Action} answered {Outcome}")]
    public static partial void DeadlineSettingsAnswered(this ILogger logger, string action, ChangeOutcome outcome);
}
