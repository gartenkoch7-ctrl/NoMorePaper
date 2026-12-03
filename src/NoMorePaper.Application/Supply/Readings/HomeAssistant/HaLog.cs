using Microsoft.Extensions.Logging;

namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>
/// Log events of Home Assistant as a meter source (Application 6220–6249, docs/kb/telemetrie.md): ids, counts and fixed
/// words only, never the address, a sensor name or the access token.
/// </summary>
internal static partial class HaLog
{
    [LoggerMessage(EventId = 6220, Level = LogLevel.Information, Message = "Account {AccountId} saved its Home Assistant source (access replaced: {Replaced})")]
    public static partial void HaSourceSaved(this ILogger logger, Guid accountId, bool replaced);

    [LoggerMessage(EventId = 6221, Level = LogLevel.Information, Message = "Account {AccountId} could not save its Home Assistant source: {Outcome}")]
    public static partial void HaSourceRefused(this ILogger logger, Guid accountId, HaSaveOutcome outcome);

    [LoggerMessage(EventId = 6222, Level = LogLevel.Information, Message = "Account {AccountId} removed its Home Assistant source")]
    public static partial void HaSourceRemoved(this ILogger logger, Guid accountId);

    [LoggerMessage(EventId = 6223, Level = LogLevel.Information, Message = "Contract {ContractId}: sensor assignment saved (assigned: {Assigned})")]
    public static partial void HaMappingSet(this ILogger logger, Guid contractId, bool assigned);

    [LoggerMessage(EventId = 6224, Level = LogLevel.Information, Message = "Contract {ContractId}: sensor assignment refused: {Outcome}")]
    public static partial void HaMappingRefused(this ILogger logger, Guid contractId, HaMappingOutcome outcome);

    [LoggerMessage(EventId = 6225, Level = LogLevel.Information, Message = "Account {AccountId} tested Home Assistant: {Status}, {Sensors} sensors checked")]
    public static partial void HaTested(this ILogger logger, Guid accountId, HaSensorStatus status, int sensors);

    [LoggerMessage(EventId = 6226, Level = LogLevel.Warning, Message = "The Home Assistant access token of account {AccountId} cannot be read; it has to be entered again")]
    public static partial void HaTokenUnreadable(this ILogger logger, Guid accountId);

    [LoggerMessage(EventId = 6227, Level = LogLevel.Warning, Message = "Contract {ContractId}: the Home Assistant sensor gave no value: {Status}")]
    public static partial void HaSensorFailed(this ILogger logger, Guid contractId, HaSensorStatus status);

    [LoggerMessage(EventId = 6229, Level = LogLevel.Warning, Message = "Home Assistant fetch failed for account {AccountId} ({ErrorType}); the others go on")]
    public static partial void HaAccountFailed(this ILogger logger, Guid accountId, string errorType);

    [LoggerMessage(EventId = 6228, Level = LogLevel.Information, Message = "Home Assistant fetch finished: {Recorded} values stored, {Failed} sensors failed")]
    public static partial void HaPollFinished(this ILogger logger, int recorded, int failed);
}
