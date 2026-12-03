using NoMorePaper.Application.Classification;

namespace NoMorePaper.Server.Contracts;

/// <summary>
/// Log events of the contracts API (Server 1750–1769 of the M6 block 1750–1799, docs/kb/telemetrie.md). Ids, fixed
/// words, outcomes and counts only: never providers, contract numbers, dates, prices or document titles.
/// </summary>
internal static partial class ContractsLog
{
    [LoggerMessage(EventId = 1750, Level = LogLevel.Debug, Message = "Contracts listed: {Count} contracts, {CostLines} cost lines")]
    public static partial void ContractsListed(this ILogger logger, int count, int costLines);

    [LoggerMessage(EventId = 1751, Level = LogLevel.Information, Message = "Contract request {Action} on {Id} answered {Outcome}")]
    public static partial void ContractAnswered(this ILogger logger, string action, Guid id, ChangeOutcome outcome);

    [LoggerMessage(EventId = 1752, Level = LogLevel.Debug, Message = "Contract {Id} read: {Found}")]
    public static partial void ContractRead(this ILogger logger, Guid id, bool found);
}
