using NoMorePaper.Application.Classification;

namespace NoMorePaper.Server.Supply.Alerts;

/// <summary>
/// Log events of the contract notes API and the contracts of <c>/api/v1</c> (Server 1760–1769, docs/kb/telemetrie.md). Ids,
/// fixed words, outcomes and counts only: never a price, a consumption, a date or a provider.
/// </summary>
internal static partial class AlertsLog
{
    [LoggerMessage(EventId = 1760, Level = LogLevel.Debug, Message = "Notes of contract {ContractId} answered: found {Found}, {Count} notes")]
    public static partial void AlertsAnswered(this ILogger logger, Guid contractId, bool found, int count);

    [LoggerMessage(EventId = 1761, Level = LogLevel.Debug, Message = "Alert settings request {Action} answered {Outcome}")]
    public static partial void AlertSettingsAnswered(this ILogger logger, string action, ChangeOutcome outcome);

    [LoggerMessage(EventId = 1762, Level = LogLevel.Debug, Message = "Alert settings request put refused (400): the body is no complete setting")]
    public static partial void AlertSettingsBodyInvalid(this ILogger logger);

    [LoggerMessage(EventId = 1763, Level = LogLevel.Debug, Message = "Contracts of the integration API answered for key {KeyId}: {Count} contracts")]
    public static partial void IntegrationContractsAnswered(this ILogger logger, Guid keyId, int count);
}
