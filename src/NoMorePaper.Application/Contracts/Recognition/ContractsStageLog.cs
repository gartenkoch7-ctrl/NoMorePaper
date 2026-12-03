using System.Diagnostics.Metrics;
using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Telemetry;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>
/// Log events and instruments of the contract stage (Application 6000–6099, docs/kb/telemetrie.md). Only ids,
/// attempts, counts, durations, fixed words and technical reasons; never names, numbers, prices or meter values.
/// </summary>
internal static partial class ContractsStageLog
{
    /// <summary>
    /// Tag on <see cref="Completed"/> and <see cref="Duration"/>: <c>matched</c> (an existing contract), <c>suggested</c>
    /// (a new one), <c>none</c>, <c>no-hints</c>, <c>skipped</c> (no owner or text) or <c>given_up</c>; on
    /// <see cref="Duration"/> also <c>retry</c>.
    /// </summary>
    public const string OutcomeTag = "nomorepaper.contracts.outcome";

    /// <summary>Tag on <see cref="RejectedValues"/>: the value (<see cref="ContractChecks.Provider"/>, …).</summary>
    public const string FieldTag = "nomorepaper.contracts.field";

    public static readonly Counter<long> Completed = ApplicationTelemetry.Meter.CreateCounter<long>(
        "nomorepaper.contracts.completed", description: "Documents whose contract stage ended; outcome matched, suggested, none, no-hints, skipped or given_up");

    public static readonly Histogram<double> Duration = ApplicationTelemetry.Meter.CreateHistogram<double>(
        "nomorepaper.contracts.duration", unit: "s", description: "Duration of one contract attempt");

    public static readonly Counter<long> RejectedValues = ApplicationTelemetry.Meter.CreateCounter<long>(
        "nomorepaper.contracts.rejected_values", description: "Values of a utility document dropped by the checks against the text");

    public static readonly Counter<long> PriceIncreases = ApplicationTelemetry.Meter.CreateCounter<long>(
        "nomorepaper.contracts.price_increases", description: "Announced price increases found in documents");

    [LoggerMessage(EventId = 6000, Level = LogLevel.Information, Message = "Looking for a contract in document {DocumentId}, attempt {Attempt}")]
    public static partial void ContractsStageStarted(this ILogger logger, Guid documentId, int attempt);

    [LoggerMessage(EventId = 6001, Level = LogLevel.Information, Message = "Document {DocumentId} goes to contract {ContractId} (by {MatchedBy}, new: {IsNew}): {TariffCount} tariffs, {ReadingCount} meter values, price increase: {Increase}, after {ElapsedMs} ms ({RejectedCount} values dropped by the checks)")]
    public static partial void ContractsStageMatched(
        this ILogger logger, Guid documentId, Guid contractId, string matchedBy, bool isNew, int tariffCount, int readingCount, bool increase, long elapsedMs, int rejectedCount);

    [LoggerMessage(EventId = 6002, Level = LogLevel.Information, Message = "Contract stage of document {DocumentId} took nothing ({Reason})")]
    public static partial void ContractsStageSkipped(this ILogger logger, Guid documentId, string reason);

    [LoggerMessage(EventId = 6003, Level = LogLevel.Debug, Message = "A recognized {Field} of document {DocumentId} was dropped: the text does not back it")]
    public static partial void ContractValueRejected(this ILogger logger, string field, Guid documentId);

    [LoggerMessage(EventId = 6004, Level = LogLevel.Warning, Message = "The local LLM stayed busy; the contract of {DocumentId} waits for the next claim (handed back: {Released})")]
    public static partial void ContractsLlmBusy(this ILogger logger, Guid documentId, bool released);

    [LoggerMessage(EventId = 6005, Level = LogLevel.Warning, Message = "Contract attempt {Attempt} for {DocumentId} failed ({Reason}); next attempt at {NextAttemptAt:O}")]
    public static partial void ContractsAttemptFailed(this ILogger logger, int attempt, Guid documentId, string reason, DateTimeOffset nextAttemptAt);

    [LoggerMessage(EventId = 6006, Level = LogLevel.Warning, Message = "Contract stage of {DocumentId} given up after attempt {Attempt} ({Reason}); the document stays done")]
    public static partial void ContractsGivenUp(this ILogger logger, Guid documentId, int attempt, string reason);

    [LoggerMessage(EventId = 6007, Level = LogLevel.Warning, Message = "Contract attempt {Attempt} for {DocumentId} lost its claim; its result is discarded")]
    public static partial void ContractsClaimLost(this ILogger logger, int attempt, Guid documentId);

    [LoggerMessage(EventId = 6008, Level = LogLevel.Error, Message = "The outcome of the contract stage of {DocumentId} could not be recorded ({ErrorType}); the job runs again when its lock expires")]
    public static partial void ContractsNotRecorded(this ILogger logger, Guid documentId, string errorType);

    [LoggerMessage(EventId = 6009, Level = LogLevel.Information, Message = "Owner, privacy or contract of document {DocumentId} changed during the contract stage; the job was handed back")]
    public static partial void ContractsDocumentChanged(this ILogger logger, Guid documentId);

    [LoggerMessage(EventId = 6010, Level = LogLevel.Information, Message = "Price increase announced in document {DocumentId} for contract {ContractId}; special cancellation deadline planned: {HasDeadline}")]
    public static partial void PriceIncreaseFound(this ILogger logger, Guid documentId, Guid contractId, bool hasDeadline);
}
