using System.Diagnostics.Metrics;
using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Telemetry;

namespace NoMorePaper.Application.Deadlines;

/// <summary>
/// Log events and instruments of the deadline stage (Application 5800–5829, docs/kb/telemetrie.md). Only ids,
/// attempts, counts, durations, fixed field names and technical reasons; never text, dates, amounts or names.
/// </summary>
internal static partial class DeadlineStageLog
{
    /// <summary>
    /// Tag on <see cref="Completed"/> and <see cref="Duration"/>: <c>found</c>, <c>none</c>, <c>no-hints</c>,
    /// <c>skipped</c> (no owner or text) or <c>given_up</c> (after the last failed attempt); on
    /// <see cref="Duration"/> also <c>retry</c> (a failed attempt with more to come).
    /// </summary>
    public const string OutcomeTag = "nomorepaper.deadlines.outcome";

    /// <summary>Tag on <see cref="RejectedValues"/>: the value (<see cref="DeadlineChecks.Date"/>, …).</summary>
    public const string FieldTag = "nomorepaper.deadlines.field";

    public static readonly Counter<long> Completed = ApplicationTelemetry.Meter.CreateCounter<long>(
        "nomorepaper.deadlines.completed", description: "Documents whose deadline stage ended; outcome found, none, no-hints, skipped or given_up");

    public static readonly Histogram<double> Duration = ApplicationTelemetry.Meter.CreateHistogram<double>(
        "nomorepaper.deadlines.duration", unit: "s", description: "Duration of one deadline attempt");

    public static readonly Counter<long> RejectedValues = ApplicationTelemetry.Meter.CreateCounter<long>(
        "nomorepaper.deadlines.rejected_values", description: "Deadlines or their values dropped by the checks against the text");

    [LoggerMessage(EventId = 5800, Level = LogLevel.Information, Message = "Looking for deadlines in document {DocumentId}, attempt {Attempt}")]
    public static partial void DeadlinesStarted(this ILogger logger, Guid documentId, int attempt);

    [LoggerMessage(EventId = 5801, Level = LogLevel.Information, Message = "Document {DocumentId}: {Count} deadlines found after {ElapsedMs} ms ({RejectedCount} values dropped by the checks)")]
    public static partial void DeadlinesFound(this ILogger logger, Guid documentId, int count, long elapsedMs, int rejectedCount);

    [LoggerMessage(EventId = 5802, Level = LogLevel.Information, Message = "Document {DocumentId} has no signal word with a date; the local LLM was not asked")]
    public static partial void NoHints(this ILogger logger, Guid documentId);

    [LoggerMessage(EventId = 5803, Level = LogLevel.Information, Message = "Deadline stage of document {DocumentId} skipped ({Reason})")]
    public static partial void DeadlinesSkipped(this ILogger logger, Guid documentId, string reason);

    [LoggerMessage(EventId = 5804, Level = LogLevel.Debug, Message = "A recognized deadline's {Field} of document {DocumentId} was dropped: the text does not back it")]
    public static partial void DeadlineValueRejected(this ILogger logger, string field, Guid documentId);

    [LoggerMessage(EventId = 5805, Level = LogLevel.Warning, Message = "The local LLM stayed busy; the deadlines of {DocumentId} wait for the next claim (handed back: {Released})")]
    public static partial void DeadlinesLlmBusy(this ILogger logger, Guid documentId, bool released);

    [LoggerMessage(EventId = 5806, Level = LogLevel.Warning, Message = "Deadline attempt {Attempt} for {DocumentId} failed ({Reason}); next attempt at {NextAttemptAt:O}")]
    public static partial void DeadlinesAttemptFailed(this ILogger logger, int attempt, Guid documentId, string reason, DateTimeOffset nextAttemptAt);

    [LoggerMessage(EventId = 5807, Level = LogLevel.Warning, Message = "Deadline stage of {DocumentId} given up after attempt {Attempt} ({Reason}); the document stays done")]
    public static partial void DeadlinesGivenUp(this ILogger logger, Guid documentId, int attempt, string reason);

    [LoggerMessage(EventId = 5808, Level = LogLevel.Warning, Message = "Deadline attempt {Attempt} for {DocumentId} lost its claim; its result is discarded")]
    public static partial void DeadlinesClaimLost(this ILogger logger, int attempt, Guid documentId);

    [LoggerMessage(EventId = 5809, Level = LogLevel.Error, Message = "The outcome of the deadline stage of {DocumentId} could not be recorded ({ErrorType}); the job runs again when its lock expires")]
    public static partial void DeadlinesNotRecorded(this ILogger logger, Guid documentId, string errorType);
}
