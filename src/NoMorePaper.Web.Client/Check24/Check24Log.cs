using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Check24;
using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Web.Client.Check24;

/// <summary>
/// Log events of the CHECK24 dialog (Web.Client 4890–4899 of the M6 block 4850–4899, docs/kb/telemetrie.md). Only the
/// commodity and fixed words: never the consumption, the postcode or the address (ADR-0029, AGENTS.md 2.4). The
/// status of a failed call is in the API client's event (4790).
/// </summary>
internal static partial class Check24Log
{
    [LoggerMessage(EventId = 4890, EventName = "Check24HandoffShown", Level = LogLevel.Debug,
        Message = "CHECK24 dialog opened: commodity {Commodity}")]
    public static partial void Check24HandoffShown(this ILogger logger, CommodityDto commodity);

    [LoggerMessage(EventId = 4891, EventName = "Check24HandoffOpened", Level = LogLevel.Information,
        Message = "CHECK24 comparison opened in the browser: commodity {Commodity}, outcome {Outcome}")]
    public static partial void Check24HandoffOpened(this ILogger logger, CommodityDto commodity, PriceComparisonOutcomeDto outcome);

    [LoggerMessage(EventId = 4892, EventName = "Check24HandoffRejected", Level = LogLevel.Information,
        Message = "CHECK24 comparison not offered: commodity {Commodity} has none")]
    public static partial void Check24HandoffRejected(this ILogger logger, CommodityDto commodity);

    [LoggerMessage(EventId = 4893, EventName = "Check24HandoffCancelled", Level = LogLevel.Debug,
        Message = "CHECK24 dialog closed without opening the comparison: commodity {Commodity}")]
    public static partial void Check24HandoffCancelled(this ILogger logger, CommodityDto commodity);

    [LoggerMessage(EventId = 4894, EventName = "Check24LinkFailed", Level = LogLevel.Warning,
        Message = "CHECK24 address could not be built: commodity {Commodity}")]
    public static partial void Check24LinkFailed(this ILogger logger, CommodityDto commodity);

    [LoggerMessage(EventId = 4895, EventName = "Check24DialogFailed", Level = LogLevel.Warning,
        Message = "CHECK24 dialog could not be opened or closed: {ExceptionType}")]
    public static partial void Check24DialogFailed(this ILogger logger, string exceptionType);
}
