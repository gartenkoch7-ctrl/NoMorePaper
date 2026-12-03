using Microsoft.Extensions.Logging;

namespace NoMorePaper.Application.Cancellation;

/// <summary>
/// Log events of the cancellation letter and the account addresses (Application 6400–6419, docs/kb/telemetrie.md). Ids,
/// the kind of letter and counts only: never the sender, the address, the postcode, the provider, a contract number or the
/// text of a letter (ADR-0029, AGENTS.md 2.4).
/// </summary>
internal static partial class CancellationLog
{
    [LoggerMessage(EventId = 6400, Level = LogLevel.Debug, Message = "Account {AccountId} previewed a {Kind} letter for contract {ContractId}; {MissingCount} mandatory values missing")]
    public static partial void LetterPreviewed(this ILogger logger, Guid accountId, Guid contractId, CancellationKind kind, int missingCount);

    [LoggerMessage(EventId = 6401, Level = LogLevel.Information, Message = "Account {AccountId} made a {Kind} letter for contract {ContractId} as document {DocumentId}")]
    public static partial void LetterCreated(this ILogger logger, Guid accountId, Guid contractId, CancellationKind kind, Guid documentId);

    [LoggerMessage(EventId = 6402, Level = LogLevel.Information, Message = "Account {AccountId} was refused a {Kind} letter for contract {ContractId}: {MissingCount} mandatory values missing")]
    public static partial void LetterBlocked(this ILogger logger, Guid accountId, Guid contractId, CancellationKind kind, int missingCount);

    [LoggerMessage(EventId = 6403, Level = LogLevel.Warning, Message = "Account {AccountId} could not have a letter for contract {ContractId} stored: {Reason}")]
    public static partial void LetterNotStored(this ILogger logger, Guid accountId, Guid contractId, string reason);

    [LoggerMessage(EventId = 6404, Level = LogLevel.Information, Message = "Account {AccountId} saved its addresses: sender {HasSender}, supply point {HasSupplyPoint}")]
    public static partial void AddressesSaved(this ILogger logger, Guid accountId, bool hasSender, bool hasSupplyPoint);

    [LoggerMessage(EventId = 6405, Level = LogLevel.Debug, Message = "Account {AccountId} read its addresses")]
    public static partial void AddressesRead(this ILogger logger, Guid accountId);

    [LoggerMessage(EventId = 6406, Level = LogLevel.Warning, Message = "Account {AccountId} was refused saving its addresses: a value is too long")]
    public static partial void AddressesRefused(this ILogger logger, Guid accountId);
}
