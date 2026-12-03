using Microsoft.Extensions.Logging;

namespace NoMorePaper.Web.Client.Supply.Alerts;

/// <summary>
/// Log events of the notes in the browser (EventId range 4880–4889, see docs/kb/telemetrie.md). Counts, switches and fixed
/// words only: never a price, a consumption, a date or a provider.
/// </summary>
internal static partial class AlertsClientLog
{
    [LoggerMessage(EventId = 4880, EventName = "ContractAlertsLoaded", Level = LogLevel.Debug, Message = "Contract notes loaded: {Count} notes")]
    public static partial void ContractAlertsLoaded(this ILogger logger, int count);

    [LoggerMessage(EventId = 4881, EventName = "AlertsFailed", Level = LogLevel.Warning, Message = "Notes action failed: {Action}; the status is in 4790")]
    public static partial void AlertsFailed(this ILogger logger, string action);

    [LoggerMessage(EventId = 4882, EventName = "AlertSettingsLoaded", Level = LogLevel.Debug, Message = "Note settings loaded")]
    public static partial void AlertSettingsLoaded(this ILogger logger);

    [LoggerMessage(EventId = 4883, EventName = "AlertSettingsSaved", Level = LogLevel.Information,
        Message = "Note settings saved: price increase {PriceIncrease}, high usage {HighUsage}, prepayment {Prepayment}")]
    public static partial void AlertSettingsSaved(this ILogger logger, bool priceIncrease, bool highUsage, bool prepayment);

    [LoggerMessage(EventId = 4884, EventName = "AlertSettingsNotSent", Level = LogLevel.Debug, Message = "Note settings not sent: field {Field}")]
    public static partial void AlertSettingsNotSent(this ILogger logger, string field);
}
