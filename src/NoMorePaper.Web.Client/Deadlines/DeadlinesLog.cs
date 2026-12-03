using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Deadlines;

namespace NoMorePaper.Web.Client.Deadlines;

/// <summary>
/// Log events of the deadlines page and the deadline kinds (EventId range 4050–4070 of the M5 block 4050–4099,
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

    [LoggerMessage(EventId = 4063, EventName = "StartDeadlinesLoaded", Level = LogLevel.Debug,
        Message = "Start page deadlines loaded: {Shown} shown, {Overdue} overdue")]
    public static partial void StartDeadlinesLoaded(this ILogger logger, int shown, int overdue);

    // The status of the failed call is in the API client's event (4790).
    [LoggerMessage(EventId = 4064, EventName = "StartDeadlinesLoadFailed", Level = LogLevel.Warning,
        Message = "Start page deadlines not loaded")]
    public static partial void StartDeadlinesLoadFailed(this ILogger logger);

    [LoggerMessage(EventId = 4065, EventName = "DocumentDeadlinesLoaded", Level = LogLevel.Debug,
        Message = "Deadlines of a document loaded: {Count}")]
    public static partial void DocumentDeadlinesLoaded(this ILogger logger, int count);

    [LoggerMessage(EventId = 4066, EventName = "DocumentDeadlineAdded", Level = LogLevel.Information,
        Message = "A deadline was added by hand: kind {Kind}")]
    public static partial void DocumentDeadlineAdded(this ILogger logger, DeadlineKindDto kind);

    [LoggerMessage(EventId = 4067, EventName = "DocumentDeadlineAddFailed", Level = LogLevel.Warning,
        Message = "A deadline could not be added, conflict: {Conflict}")]
    public static partial void DocumentDeadlineAddFailed(this ILogger logger, bool conflict);

    [LoggerMessage(EventId = 4068, EventName = "DocumentDeadlinesLoadFailed", Level = LogLevel.Warning,
        Message = "Deadlines of a document not loaded")]
    public static partial void DocumentDeadlinesLoadFailed(this ILogger logger);

    [LoggerMessage(EventId = 4069, EventName = "DocumentDeadlineSimilarAsked", Level = LogLevel.Information,
        Message = "A deadline added by hand resembles a recognized one: asked first")]
    public static partial void DocumentDeadlineSimilarAsked(this ILogger logger);

    [LoggerMessage(EventId = 4070, EventName = "DocumentDeadlineConfirmedAsRecognized", Level = LogLevel.Information,
        Message = "A deadline added by hand was the recognized one: confirmed instead")]
    public static partial void DocumentDeadlineConfirmedAsRecognized(this ILogger logger);
}
