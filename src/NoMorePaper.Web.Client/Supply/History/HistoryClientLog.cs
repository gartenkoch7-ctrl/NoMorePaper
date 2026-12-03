using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Web.Client.Supply.History;

/// <summary>
/// Log events of the history page in the browser (EventId range 4550–4599, see docs/kb/telemetrie.md). Settings,
/// counts and keys only: never a price, a consumption, a date or a provider.
/// </summary>
internal static partial class HistoryClientLog
{
    [LoggerMessage(EventId = 4550, EventName = "HistoryLoaded", Level = LogLevel.Debug,
        Message = "History loaded: range {Range}, view {View}, {Rows} rows, {Points} chart points")]
    public static partial void HistoryLoaded(this ILogger logger, HistoryRangeDto range, HistoryViewDto view, int rows, int points);

    [LoggerMessage(EventId = 4551, EventName = "HistoryLoadFailed", Level = LogLevel.Warning,
        Message = "History not loaded; the status is in 4790")]
    public static partial void HistoryLoadFailed(this ILogger logger);

    [LoggerMessage(EventId = 4552, EventName = "HistoryChartKey", Level = LogLevel.Debug,
        Message = "History chart: key {Key} moved to point {Index} of {Count}")]
    public static partial void HistoryChartKey(this ILogger logger, string key, int index, int count);

    [LoggerMessage(EventId = 4553, EventName = "HistoryEmpty", Level = LogLevel.Debug,
        Message = "History without chart: view {View}, {Points} values")]
    public static partial void HistoryEmpty(this ILogger logger, HistoryViewDto view, int points);
}
