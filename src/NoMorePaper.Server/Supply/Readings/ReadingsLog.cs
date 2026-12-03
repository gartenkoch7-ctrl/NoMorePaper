using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Application.Supply.Readings.HomeAssistant;

namespace NoMorePaper.Server.Supply.Readings;

/// <summary>
/// Log events of the meter values API (Server 1950–1999, docs/kb/telemetrie.md). Ids, fixed words and outcomes only:
/// never a meter value, a provider, an address or a token.
/// </summary>
internal static partial class ReadingsLog
{
    [LoggerMessage(EventId = 1950, Level = LogLevel.Debug, Message = "Readings of contract {ContractId} listed: {Found}")]
    public static partial void ReadingsListed(this ILogger logger, Guid contractId, bool found);

    [LoggerMessage(EventId = 1951, Level = LogLevel.Information, Message = "Reading request for contract {ContractId} answered {Outcome}")]
    public static partial void ReadingAnswered(this ILogger logger, Guid contractId, RecordOutcome outcome);

    [LoggerMessage(EventId = 1952, Level = LogLevel.Information, Message = "POST /api/v1/readings of API key {KeyId} answered {Outcome}")]
    public static partial void ApiReadingAnswered(this ILogger logger, Guid keyId, RecordOutcome outcome);

    [LoggerMessage(EventId = 1953, Level = LogLevel.Debug, Message = "Home Assistant source request {Action} answered")]
    public static partial void HaSourceAnswered(this ILogger logger, string action);

    [LoggerMessage(EventId = 1954, Level = LogLevel.Information, Message = "Home Assistant source save answered {Outcome}")]
    public static partial void HaSaveAnswered(this ILogger logger, HaSaveOutcome outcome);

    [LoggerMessage(EventId = 1955, Level = LogLevel.Information, Message = "Home Assistant sensor assignment answered {Outcome}")]
    public static partial void HaMappingAnswered(this ILogger logger, HaMappingOutcome outcome);

    [LoggerMessage(EventId = 1956, Level = LogLevel.Information, Message = "Home Assistant connection test answered {Status}")]
    public static partial void HaTestAnswered(this ILogger logger, HaSensorStatus status);

    [LoggerMessage(EventId = 1957, Level = LogLevel.Debug, Message = "Photo proposal for contract {ContractId} answered {Status}")]
    public static partial void PhotoProposalAnswered(this ILogger logger, Guid contractId, PhotoProposalStatus status);
}
