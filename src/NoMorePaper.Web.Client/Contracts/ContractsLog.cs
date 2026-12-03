using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Web.Client.Contracts;

/// <summary>
/// Log events of the contract pages (EventId 4850–4869 of the M6 block 4850–4899, see docs/kb/telemetrie.md). Only
/// counts, commodities and fixed words are logged, never providers, numbers, prices or document titles. Failed calls
/// are logged by the API client as well (operation and status).
/// </summary>
internal static partial class ContractsLog
{
    [LoggerMessage(EventId = 4850, EventName = "ContractsLoaded", Level = LogLevel.Debug,
        Message = "Contracts loaded: {Contracts} contracts, {Suggestions} suggestions")]
    public static partial void ContractsLoaded(this ILogger logger, int contracts, int suggestions);

    [LoggerMessage(EventId = 4851, EventName = "ContractLoaded", Level = LogLevel.Debug,
        Message = "A contract was loaded: {Documents} documents, {Years} years of costs")]
    public static partial void ContractLoaded(this ILogger logger, int documents, int years);

    [LoggerMessage(EventId = 4852, EventName = "ContractCreated", Level = LogLevel.Information,
        Message = "A contract was created: {Commodity}")]
    public static partial void ContractCreated(this ILogger logger, CommodityDto commodity);

    [LoggerMessage(EventId = 4853, EventName = "ContractChanged", Level = LogLevel.Information,
        Message = "A contract was changed")]
    public static partial void ContractChanged(this ILogger logger);

    [LoggerMessage(EventId = 4854, EventName = "ContractConfirmed", Level = LogLevel.Information,
        Message = "A contract was confirmed")]
    public static partial void ContractConfirmed(this ILogger logger);

    [LoggerMessage(EventId = 4855, EventName = "ContractEnded", Level = LogLevel.Information,
        Message = "A contract was ended")]
    public static partial void ContractEnded(this ILogger logger);

    [LoggerMessage(EventId = 4856, EventName = "ContractDiscarded", Level = LogLevel.Information,
        Message = "A suggested contract was discarded")]
    public static partial void ContractDiscarded(this ILogger logger);

    [LoggerMessage(EventId = 4857, EventName = "ContractDocumentLinked", Level = LogLevel.Information,
        Message = "A document was put on a contract")]
    public static partial void ContractDocumentLinked(this ILogger logger);

    [LoggerMessage(EventId = 4858, EventName = "ContractDocumentUnlinked", Level = LogLevel.Information,
        Message = "A document was taken off a contract")]
    public static partial void ContractDocumentUnlinked(this ILogger logger);

    [LoggerMessage(EventId = 4859, EventName = "ContractCancellationDeadlineSet", Level = LogLevel.Information,
        Message = "The cancellation date of a contract was entered as a deadline")]
    public static partial void ContractCancellationDeadlineSet(this ILogger logger);

    [LoggerMessage(EventId = 4860, EventName = "ContractActionFailed", Level = LogLevel.Warning,
        Message = "Contract action {Action} failed")]
    public static partial void ContractActionFailed(this ILogger logger, string action);

    [LoggerMessage(EventId = 4861, EventName = "ContractFormRefused", Level = LogLevel.Debug,
        Message = "Contract form not sent: {Field} missing or invalid")]
    public static partial void ContractFormRefused(this ILogger logger, string field);

    [LoggerMessage(EventId = 4862, EventName = "ContractsFiltered", Level = LogLevel.Debug,
        Message = "Contracts filtered by commodity: {Shown} shown")]
    public static partial void ContractsFiltered(this ILogger logger, int shown);

    [LoggerMessage(EventId = 4863, EventName = "ContractPlaceholderUsed", Level = LogLevel.Debug,
        Message = "Action {Action} of another track used before it exists")]
    public static partial void ContractPlaceholderUsed(this ILogger logger, string action);
}
