using Microsoft.Extensions.Logging;

namespace NoMorePaper.Application.Supply.History;

/// <summary>
/// Log events of the contract history (Application 6300–6309, docs/kb/telemetrie.md). Ids, settings and counts only:
/// never a price, a consumption, a date or a provider.
/// </summary>
internal static partial class HistoryLog
{
    [LoggerMessage(EventId = 6300, Level = LogLevel.Debug,
        Message = "History of contract {ContractId} built: range {Range}, view {View}, step {Step}, {Points} points, summary {HasSummary}")]
    public static partial void HistoryBuilt(
        this ILogger logger, Guid contractId, HistoryRange range, HistoryView view, HistoryStep step, int points, bool hasSummary);
}
