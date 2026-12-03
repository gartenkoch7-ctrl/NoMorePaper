namespace NoMorePaper.Server.Supply.History;

/// <summary>
/// Log events of the history API (Server 1780–1789, docs/kb/telemetrie.md). Ids and field words only: never a price,
/// a consumption or a provider.
/// </summary>
internal static partial class HistoryLog
{
    [LoggerMessage(EventId = 1780, Level = LogLevel.Debug, Message = "History of contract {ContractId} answered: {Found}")]
    public static partial void HistoryAnswered(this ILogger logger, Guid contractId, bool found);

    [LoggerMessage(EventId = 1781, Level = LogLevel.Debug, Message = "History request refused (400): {Field} is not a known choice")]
    public static partial void HistoryRefused(this ILogger logger, string field);
}
