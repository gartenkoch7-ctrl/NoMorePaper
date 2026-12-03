using Microsoft.Extensions.Logging;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Readings;

namespace NoMorePaper.Application.Supply.Readings;

/// <summary>
/// Log events of storing meter values (Application 6200–6249, docs/kb/telemetrie.md): ids and fixed words only, never a
/// meter value, a provider, a document or a token.
/// </summary>
internal static partial class ReadingIngestLog
{
    [LoggerMessage(EventId = 6200, Level = LogLevel.Information, Message = "Meter {MeterId}: reading from {Source} {Outcome} (conflict: {Conflict})")]
    public static partial void ReadingRecorded(this ILogger logger, Guid meterId, ReadingSource source, RecordOutcome outcome, bool conflict);

    [LoggerMessage(EventId = 6201, Level = LogLevel.Information, Message = "Reading from {Source} refused: {Outcome}")]
    public static partial void ReadingRefused(this ILogger logger, ReadingSource source, RecordOutcome outcome);

    [LoggerMessage(EventId = 6202, Level = LogLevel.Information, Message = "Meter {MeterId}: reading from {Source} looks odd ({Finding}); asked the person")]
    public static partial void ReadingNeedsConfirmation(this ILogger logger, Guid meterId, ReadingSource source, PlausibilityKind finding);

    [LoggerMessage(EventId = 6203, Level = LogLevel.Warning, Message = "Meter {MeterId}: a second writer stored the same day first; trying again")]
    public static partial void ReadingRaced(this ILogger logger, Guid meterId);

    [LoggerMessage(EventId = 6210, Level = LogLevel.Debug, Message = "Meter photo proposal for contract {ContractId}: {Status}")]
    public static partial void PhotoProposed(this ILogger logger, Guid contractId, PhotoProposalStatus status);
}
