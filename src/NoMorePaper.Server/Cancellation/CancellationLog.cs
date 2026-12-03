using NoMorePaper.Application.Classification;

namespace NoMorePaper.Server.Cancellation;

/// <summary>
/// Log events of the cancellation and address API (Server 1770–1779 of the M6 block 1750–1799, docs/kb/telemetrie.md).
/// Ids, fixed words, outcomes and counts only: never the sender, the address, the postcode or the text of a letter.
/// </summary>
internal static partial class CancellationLog
{
    [LoggerMessage(EventId = 1770, Level = LogLevel.Information, Message = "Cancellation request {Action} on contract {ContractId} answered {Outcome}; {MissingCount} mandatory values missing")]
    public static partial void CancellationAnswered(this ILogger logger, string action, Guid contractId, ChangeOutcome outcome, int missingCount);

    [LoggerMessage(EventId = 1771, Level = LogLevel.Debug, Message = "Cancellation request {Action} on contract {ContractId} refused: the body is no complete request")]
    public static partial void CancellationBodyInvalid(this ILogger logger, string action, Guid contractId);

    [LoggerMessage(EventId = 1772, Level = LogLevel.Debug, Message = "Addresses request {Action} answered {Outcome}")]
    public static partial void AddressesAnswered(this ILogger logger, string action, ChangeOutcome outcome);
}
