using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Web.Client.Readings;

/// <summary>
/// Log events of the meter value pages in the browser (EventId range 4450–4499, see docs/kb/telemetrie.md). Only
/// counts, flags and names: never a meter value, a contract, an address or the access token.
/// </summary>
internal static partial class ReadingsClientLog
{
    [LoggerMessage(EventId = 4450, EventName = "ReadingsLoaded", Level = LogLevel.Debug,
        Message = "Latest meter values loaded: {Count}")]
    public static partial void ReadingsLoaded(this ILogger logger, int count);

    [LoggerMessage(EventId = 4451, EventName = "ReadingSaved", Level = LogLevel.Information,
        Message = "Meter value saved: source {Source}, outcome {Outcome}")]
    public static partial void ReadingSaved(this ILogger logger, string source, ReadingSaveOutcomeDto outcome);

    [LoggerMessage(EventId = 4452, EventName = "ReadingNeedsConfirmation", Level = LogLevel.Information,
        Message = "Meter value looks odd ({Warning}); asked the person to confirm")]
    public static partial void ReadingNeedsConfirmation(this ILogger logger, ReadingWarningDto warning);

    [LoggerMessage(EventId = 4453, EventName = "ReadingNotSent", Level = LogLevel.Debug,
        Message = "Meter value form not sent: {Reason}")]
    public static partial void ReadingNotSent(this ILogger logger, string reason);

    [LoggerMessage(EventId = 4454, EventName = "ReadingsCallFailed", Level = LogLevel.Warning,
        Message = "Meter value call {Operation} failed")]
    public static partial void ReadingsCallFailed(this ILogger logger, string operation);

    [LoggerMessage(EventId = 4460, EventName = "MeterPhotoUploaded", Level = LogLevel.Information,
        Message = "Meter photo uploaded for reading")]
    public static partial void MeterPhotoUploaded(this ILogger logger);

    [LoggerMessage(EventId = 4461, EventName = "MeterPhotoProposed", Level = LogLevel.Information,
        Message = "Meter photo proposal: {Status} after {Checks} checks")]
    public static partial void MeterPhotoProposed(this ILogger logger, MeterPhotoStatusDto status, int checks);

    [LoggerMessage(EventId = 4462, EventName = "MeterPhotoGaveUp", Level = LogLevel.Warning,
        Message = "Meter photo proposal not ready after {Checks} checks")]
    public static partial void MeterPhotoGaveUp(this ILogger logger, int checks);

    [LoggerMessage(EventId = 4463, EventName = "MeterPhotoCorrect", Level = LogLevel.Debug,
        Message = "Meter photo proposal sent to the hand form for correction")]
    public static partial void MeterPhotoCorrect(this ILogger logger);

    [LoggerMessage(EventId = 4470, EventName = "HaSourceLoaded", Level = LogLevel.Debug,
        Message = "Home Assistant source loaded: secret stored {Stored}, contracts {Count}")]
    public static partial void HaSourceLoaded(this ILogger logger, bool stored, int count);

    [LoggerMessage(EventId = 4471, EventName = "HaSourceSaved", Level = LogLevel.Information,
        Message = "Home Assistant source saved, secret replaced: {Replaced}")]
    public static partial void HaSourceSaved(this ILogger logger, bool replaced);

    [LoggerMessage(EventId = 4472, EventName = "HaSourceDisconnected", Level = LogLevel.Information,
        Message = "Home Assistant source removed")]
    public static partial void HaSourceDisconnected(this ILogger logger);

    [LoggerMessage(EventId = 4473, EventName = "HaSensorAssigned", Level = LogLevel.Information,
        Message = "Sensor assignment changed, assigned: {Assigned}")]
    public static partial void HaSensorAssigned(this ILogger logger, bool assigned);

    [LoggerMessage(EventId = 4474, EventName = "HaTested", Level = LogLevel.Information,
        Message = "Home Assistant tested: {Connection}, sensors offered {Sensors}")]
    public static partial void HaTested(this ILogger logger, HaSensorStatusDto connection, int sensors);

    [LoggerMessage(EventId = 4475, EventName = "HaCallFailed", Level = LogLevel.Warning,
        Message = "Home Assistant call {Operation} failed")]
    public static partial void HaCallFailed(this ILogger logger, string operation);
}
