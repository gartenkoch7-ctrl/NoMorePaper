using NoMorePaper.Application.Check24;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Server.Check24;

/// <summary>
/// Log events of the CHECK24 link API (Server 1790–1799 of the M6 block 1750–1799, docs/kb/telemetrie.md). Only the
/// commodity and the outcome: never the consumption, the postcode or the address (ADR-0029, AGENTS.md 2.4). The link
/// is built for every change in the dialog, so these are Debug; opening and rejecting are logged by the dialog.
/// </summary>
internal static partial class Check24Log
{
    [LoggerMessage(EventId = 1790, EventName = "Check24LinkBuilt", Level = LogLevel.Debug,
        Message = "CHECK24 link built: commodity {Commodity}, outcome {Outcome}")]
    public static partial void Check24LinkBuilt(this ILogger logger, Commodity commodity, HandoffOutcome outcome);

    [LoggerMessage(EventId = 1791, EventName = "Check24RequestInvalid", Level = LogLevel.Debug,
        Message = "CHECK24 link refused: the body is no link request")]
    public static partial void Check24RequestInvalid(this ILogger logger);
}
