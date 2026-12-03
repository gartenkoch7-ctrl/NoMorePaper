using Microsoft.Extensions.Logging;

namespace NoMorePaper.Infrastructure.Processing;

/// <summary>
/// Log events of the deadline stage in the queue (Infrastructure 3451, block 3450–3469 shared with
/// <c>DeadlineAssessorLog</c>, docs/kb/telemetrie.md). Only ids.
/// </summary>
internal static partial class DeadlineQueueLog
{
    [LoggerMessage(EventId = 3451, Level = LogLevel.Information, Message = "An edit of document {DocumentId} took over its deadline stage; a running attempt loses its claim")]
    public static partial void DeadlinesTakenOver(this ILogger logger, Guid documentId);
}
