using Microsoft.Extensions.Logging;

namespace NoMorePaper.Infrastructure.Recognition;

/// <summary>
/// Log events of the deadline request to the local LLM (Infrastructure 3450, block 3450–3469 shared with
/// <c>DeadlineQueueLog</c>, docs/kb/telemetrie.md);
/// failures of the request itself use the events of <see cref="OllamaLog"/>. Never text, dates, amounts or names.
/// </summary>
internal static partial class DeadlineAssessorLog
{
    [LoggerMessage(EventId = 3450, Level = LogLevel.Information, Message = "Model read {ExcerptLength} characters for deadlines ({PromptEvalCount} prompt tokens) after {ElapsedMs} ms and named {Count}")]
    public static partial void DeadlinesAssessed(this ILogger logger, int excerptLength, int promptEvalCount, long elapsedMs, int count);
}
