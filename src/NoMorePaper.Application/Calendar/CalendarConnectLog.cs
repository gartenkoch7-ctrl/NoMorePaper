using Microsoft.Extensions.Logging;

namespace NoMorePaper.Application.Calendar;

/// <summary>
/// Log events of connecting and disconnecting a calendar (Application 5916–5921, docs/kb/telemetrie.md). Account
/// id, counts and problem classes only: never the Apple ID, the password, an address or a title.
/// </summary>
internal static partial class CalendarConnectLog
{
    [LoggerMessage(EventId = 5916, Level = LogLevel.Information, Message = "Account {AccountId} connected its calendar")]
    public static partial void CalendarConnected(this ILogger logger, Guid accountId);

    [LoggerMessage(EventId = 5917, Level = LogLevel.Information, Message = "Connecting the calendar of account {AccountId} failed: {Problem}")]
    public static partial void ConnectFailed(this ILogger logger, Guid accountId, CalendarProblem problem);

    [LoggerMessage(EventId = 5918, Level = LogLevel.Debug, Message = "Connecting the calendar of account {AccountId} refused, missing or too long: {Outcome}")]
    public static partial void ConnectInvalid(this ILogger logger, Guid accountId, CalendarConnectOutcome outcome);

    [LoggerMessage(EventId = 5919, Message = "Calendar of account {AccountId} disconnected: {Deleted} events taken out, {Left} left in it")]
    public static partial void CalendarDisconnected(this ILogger logger, LogLevel level, Guid accountId, int deleted, int left);

    [LoggerMessage(EventId = 5920, Level = LogLevel.Warning, Message = "Disconnecting the calendar of account {AccountId} postponed: {Problem}; it stays connected unless the account is removed")]
    public static partial void DisconnectPostponed(this ILogger logger, Guid accountId, CalendarProblem problem);

    [LoggerMessage(EventId = 5921, Level = LogLevel.Warning, Message = "Events of account {AccountId} could not be taken out while disconnecting: {Problem}")]
    public static partial void EventsNotTakenOut(this ILogger logger, Guid accountId, string problem);
}
