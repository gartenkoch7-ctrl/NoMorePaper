using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Deadlines;

namespace NoMorePaper.Web.Client.Deadlines;

/// <summary>
/// Log events of the deadlines page and the deadline kinds (EventId range 4050–4062 of the M5 block 4050–4099,
/// see docs/kb/telemetrie.md). Only counts, fixed words and states are logged, never titles, correspondents or
/// descriptions. Failed calls are logged by the API client as well (operation and status).
/// </summary>
internal static partial class DeadlinesLog
{
    [LoggerMessage(EventId = 4050, EventName = "DeadlinesLoaded", Level = LogLevel.Debug,
        Message = "Deadlines loaded: {Open} open, {Done} done")]
    public static partial void DeadlinesLoaded(this ILogger logger, int open, int done);

    [LoggerMessage(EventId = 4051, EventName = "DeadlineConfirmed", Level = LogLevel.Information,
        Message = "A deadline was confirmed")]
    public static partial void DeadlineConfirmed(this ILogger logger);

    [LoggerMessage(EventId = 4052, EventName = "DeadlineDismissed", Level = LogLevel.Information,
        Message = "A deadline was dismissed")]
    public static partial void DeadlineDismissed(this ILogger logger);

    [LoggerMessage(EventId = 4053, EventName = "DeadlineMarkedDone", Level = LogLevel.Information,
        Message = "A deadline was marked done")]
    public static partial void DeadlineMarkedDone(this ILogger logger);

    [LoggerMessage(EventId = 4054, EventName = "DeadlineReopened", Level = LogLevel.Information,
        Message = "A deadline was reopened")]
    public static partial void DeadlineReopened(this ILogger logger);

    [LoggerMessage(EventId = 4055, EventName = "DeadlineChanged", Level = LogLevel.Information,
        Message = "A deadline was changed: kind {Kind}")]
    public static partial void DeadlineChanged(this ILogger logger, DeadlineKindDto kind);

    // A 409 is logged as 4057; the status of any other failure is in the API client's own event.
    [LoggerMessage(EventId = 4056, EventName = "DeadlineActionFailed", Level = LogLevel.Warning,
        Message = "Deadline action {Action} failed")]
    public static partial void DeadlineActionFailed(this ILogger logger, string action);

    [LoggerMessage(EventId = 4057, EventName = "DeadlineChangedMeanwhile", Level = LogLevel.Information,
        Message = "Deadline action {Action} refused with 409; the list is loaded again")]
    public static partial void DeadlineChangedMeanwhile(this ILogger logger, string action);

    [LoggerMessage(EventId = 4058, EventName = "DeadlinesDoneShown", Level = LogLevel.Debug,
        Message = "Done deadlines shown: {Shown}")]
    public static partial void DeadlinesDoneShown(this ILogger logger, bool shown);

    [LoggerMessage(EventId = 4059, EventName = "DeadlineFormRefused", Level = LogLevel.Debug,
        Message = "Deadline form not sent: {Field} missing")]
    public static partial void DeadlineFormRefused(this ILogger logger, string field);

    [LoggerMessage(EventId = 4060, EventName = "DeadlineKindsLoaded", Level = LogLevel.Debug,
        Message = "Deadline kind settings loaded: {Count} kinds")]
    public static partial void DeadlineKindsLoaded(this ILogger logger, int count);

    [LoggerMessage(EventId = 4061, EventName = "DeadlineKindsSaved", Level = LogLevel.Information,
        Message = "Deadline kind settings saved: {Automatic} automatic, {Never} never")]
    public static partial void DeadlineKindsSaved(this ILogger logger, int automatic, int never);

    [LoggerMessage(EventId = 4062, EventName = "DeadlineKindsSaveFailed", Level = LogLevel.Warning,
        Message = "Deadline kind settings not saved: {Reason}")]
    public static partial void DeadlineKindsSaveFailed(this ILogger logger, string reason);
}
