using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Calendar;

namespace NoMorePaper.Web.Client.Calendar;

/// <summary>
/// Log events of the calendar section (Web.Client 4150–4155, docs/kb/telemetrie.md). States and fixed words only:
/// never the Apple ID or the password. Failed calls are logged by the API client as well (operation and status).
/// </summary>
internal static partial class CalendarSectionLog
{
    [LoggerMessage(EventId = 4150, Level = LogLevel.Debug, Message = "Calendar state loaded: {Status}")]
    public static partial void CalendarLoaded(this ILogger logger, CalendarStatusDto status);

    [LoggerMessage(EventId = 4151, Level = LogLevel.Information, Message = "Calendar connected")]
    public static partial void CalendarConnected(this ILogger logger);

    [LoggerMessage(EventId = 4152, Level = LogLevel.Debug, Message = "Calendar not connected: field {Field} refused")]
    public static partial void CalendarConnectFailed(this ILogger logger, string field);

    [LoggerMessage(EventId = 4153, Level = LogLevel.Debug, Message = "Calendar not connected: {Field} missing")]
    public static partial void CalendarConnectIncomplete(this ILogger logger, string field);

    [LoggerMessage(EventId = 4154, Level = LogLevel.Information, Message = "Calendar disconnected")]
    public static partial void CalendarDisconnected(this ILogger logger);

    [LoggerMessage(EventId = 4155, Level = LogLevel.Debug, Message = "Calendar not disconnected")]
    public static partial void CalendarDisconnectFailed(this ILogger logger);
}
