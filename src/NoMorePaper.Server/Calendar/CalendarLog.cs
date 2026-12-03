using NoMorePaper.Application.Calendar;

namespace NoMorePaper.Server.Calendar;

/// <summary>
/// Log events of the calendar settings API (Server 1850–1852, docs/kb/telemetrie.md). Outcomes only: never the
/// Apple ID, the password or an address. Who did what is logged by the use cases (Application 5916–5921).
/// </summary>
internal static partial class CalendarLog
{
    [LoggerMessage(EventId = 1850, Level = LogLevel.Debug, Message = "Calendar connect answered: {Outcome}")]
    public static partial void ConnectAnswered(this ILogger logger, CalendarConnectOutcome outcome);

    [LoggerMessage(EventId = 1851, Level = LogLevel.Debug, Message = "Calendar disconnect answered: {Outcome}")]
    public static partial void DisconnectAnswered(this ILogger logger, CalendarDisconnectOutcome outcome);

    [LoggerMessage(EventId = 1852, Level = LogLevel.Debug, Message = "Calendar connect refused: the body is no connect request")]
    public static partial void CalendarBodyInvalid(this ILogger logger);
}
