using Microsoft.Extensions.Logging;

namespace NoMorePaper.Infrastructure.Calendar;

/// <summary>
/// Log events of the CalDAV client (Infrastructure 3052–3065, docs/kb/telemetrie.md). Only operations, status
/// codes, counts and error types; never the Apple ID, a password, an address or an event.
/// </summary>
internal static partial class CalDavLog
{
    [LoggerMessage(EventId = 3052, Level = LogLevel.Information, Message = "Found the own calendar among {Collections} collections")]
    public static partial void CalendarFound(this ILogger logger, int collections);

    [LoggerMessage(EventId = 3053, Level = LogLevel.Information, Message = "Created the own calendar")]
    public static partial void CalendarCreated(this ILogger logger);

    [LoggerMessage(EventId = 3054, Level = LogLevel.Warning, Message = "Creating the own calendar was refused with status {StatusCode}; it has to be created on a device")]
    public static partial void CalendarCreationRefused(this ILogger logger, int statusCode);

    [LoggerMessage(EventId = 3055, Level = LogLevel.Warning, Message = "The calendar refused the credentials ({Operation})")]
    public static partial void SignInRefused(this ILogger logger, string operation);

    [LoggerMessage(EventId = 3056, Level = LogLevel.Warning, Message = "The calendar asked to slow down with status {StatusCode} ({Operation}), retry after {RetryAfterSeconds} s")]
    public static partial void Throttled(this ILogger logger, int statusCode, string operation, double? retryAfterSeconds);

    [LoggerMessage(EventId = 3057, Level = LogLevel.Warning, Message = "The calendar answered {Operation} unexpectedly ({Reason}, status {StatusCode})")]
    public static partial void UnexpectedAnswer(this ILogger logger, string operation, string reason, int statusCode);

    [LoggerMessage(EventId = 3058, Level = LogLevel.Warning, Message = "The calendar is not reachable ({Operation}, {ErrorType})")]
    public static partial void Unreachable(this ILogger logger, string operation, string errorType);

    [LoggerMessage(EventId = 3059, Level = LogLevel.Warning, Message = "The calendar did not answer {Operation} within {TimeoutSeconds} s")]
    public static partial void TimedOut(this ILogger logger, string operation, double timeoutSeconds);

    [LoggerMessage(EventId = 3060, Level = LogLevel.Warning, Message = "The calendar failed on its side with status {StatusCode} ({Operation})")]
    public static partial void ServerFailed(this ILogger logger, int statusCode, string operation);

    [LoggerMessage(EventId = 3061, Level = LogLevel.Warning, Message = "A calendar address outside the calendar service was not used ({Operation}, {Reason})")]
    public static partial void ForeignTarget(this ILogger logger, string operation, string reason);

    [LoggerMessage(EventId = 3062, Level = LogLevel.Debug, Message = "Event written ({Precondition}, status {StatusCode})")]
    public static partial void EventWritten(this ILogger logger, string precondition, int statusCode);

    [LoggerMessage(EventId = 3063, Level = LogLevel.Information, Message = "The event changed in the calendar or was there already ({Precondition}); the write was refused")]
    public static partial void PreconditionFailed(this ILogger logger, string precondition);

    [LoggerMessage(EventId = 3064, Level = LogLevel.Debug, Message = "Event deleted (status {StatusCode})")]
    public static partial void EventDeleted(this ILogger logger, int statusCode);

    [LoggerMessage(EventId = 3065, Level = LogLevel.Debug, Message = "Listed the versions of {Events} events")]
    public static partial void VersionsListed(this ILogger logger, int events);
}
