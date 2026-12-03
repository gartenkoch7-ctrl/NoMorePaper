using Microsoft.Extensions.Logging;

namespace NoMorePaper.Application.Supply.Alerts;

/// <summary>
/// Log events of the contract notes (Application 6310–6329, docs/kb/telemetrie.md). Ids, switches and counts only: never a
/// price, a consumption, a date or a provider.
/// </summary>
internal static partial class AlertsLog
{
    [LoggerMessage(EventId = 6310, Level = LogLevel.Debug, Message = "Notes of contract {ContractId} worked out: {Count} notes")]
    public static partial void AlertsEvaluated(this ILogger logger, Guid contractId, int count);

    [LoggerMessage(EventId = 6311, Level = LogLevel.Information,
        Message = "Account {AccountId} saved its note settings: price increase {PriceIncrease}, high usage {HighUsage}, prepayment {Prepayment}")]
    public static partial void AlertSettingsSaved(this ILogger logger, Guid accountId, bool priceIncrease, bool highUsage, bool prepayment);

    [LoggerMessage(EventId = 6312, Level = LogLevel.Information, Message = "Account {AccountId} was refused note settings: a threshold is out of range")]
    public static partial void AlertSettingsRefused(this ILogger logger, Guid accountId);

    [LoggerMessage(EventId = 6313, Level = LogLevel.Debug, Message = "Contracts for the integration API listed for account {AccountId}: {Count} contracts")]
    public static partial void IntegrationContractsListed(this ILogger logger, Guid accountId, int count);
}
