using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Classification;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts;

/// <summary>
/// Log events of the contract use cases (Application 6100–6119, docs/kb/telemetrie.md). Ids, commodities, outcomes
/// and fixed words only: never providers, contract numbers, dates, prices or document titles.
/// </summary>
internal static partial class ContractLog
{
    [LoggerMessage(EventId = 6100, Level = LogLevel.Information, Message = "Account {AccountId} created contract {ContractId} for {Commodity}")]
    public static partial void ContractCreated(this ILogger logger, Guid contractId, Guid accountId, Commodity commodity);

    [LoggerMessage(EventId = 6101, Level = LogLevel.Information, Message = "Account {AccountId} confirmed contract {ContractId}")]
    public static partial void ContractConfirmed(this ILogger logger, Guid contractId, Guid accountId);

    [LoggerMessage(EventId = 6102, Level = LogLevel.Information, Message = "Account {AccountId} changed contract {ContractId}")]
    public static partial void ContractChanged(this ILogger logger, Guid contractId, Guid accountId);

    [LoggerMessage(EventId = 6103, Level = LogLevel.Information, Message = "Account {AccountId} ended contract {ContractId}")]
    public static partial void ContractEnded(this ILogger logger, Guid contractId, Guid accountId);

    [LoggerMessage(EventId = 6104, Level = LogLevel.Information, Message = "Account {AccountId} discarded the suggested contract {ContractId}")]
    public static partial void ContractDiscarded(this ILogger logger, Guid contractId, Guid accountId);

    [LoggerMessage(EventId = 6105, Level = LogLevel.Information, Message = "Account {AccountId} put document {DocumentId} on contract {ContractId}")]
    public static partial void ContractDocumentLinked(this ILogger logger, Guid contractId, Guid documentId, Guid accountId);

    [LoggerMessage(EventId = 6106, Level = LogLevel.Information, Message = "Account {AccountId} took document {DocumentId} off contract {ContractId}")]
    public static partial void ContractDocumentUnlinked(this ILogger logger, Guid contractId, Guid documentId, Guid accountId);

    [LoggerMessage(EventId = 6107, Level = LogLevel.Warning, Message = "Account {AccountId} was refused ({Outcome}): {Action} on contract {ContractId}")]
    public static partial void ContractChangeRefused(this ILogger logger, Guid accountId, ChangeOutcome outcome, string action, Guid contractId);

    [LoggerMessage(EventId = 6108, Level = LogLevel.Information, Message = "Account {AccountId} added deadline {DeadlineId} for the cancellation of contract {ContractId} to document {DocumentId}")]
    public static partial void CancellationDeadlineAdded(this ILogger logger, Guid deadlineId, Guid contractId, Guid documentId, Guid accountId);

    [LoggerMessage(EventId = 6109, Level = LogLevel.Information, Message = "Account {AccountId} asked for the cancellation deadline of contract {ContractId}; deadline {DeadlineId} exists already")]
    public static partial void CancellationDeadlineExists(this ILogger logger, Guid deadlineId, Guid contractId, Guid accountId);
}
