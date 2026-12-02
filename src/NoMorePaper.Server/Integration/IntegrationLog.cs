namespace NoMorePaper.Server.Integration;

/// <summary>
/// Log events of the integration API (Server 1900–1949, docs/kb/telemetrie.md). Ids and fixed words only: never a
/// token, its hash or the Authorization header.
/// </summary>
internal static partial class IntegrationLog
{
    [LoggerMessage(EventId = 1900, Level = LogLevel.Warning, Message = "Refused a request to the integration API: {Reason}")]
    public static partial void ApiKeyRejected(this ILogger logger, string reason);

    [LoggerMessage(EventId = 1901, Level = LogLevel.Debug, Message = "Integration request of account {AccountId} with API key {KeyId}")]
    public static partial void ApiKeyAccepted(this ILogger logger, Guid accountId, Guid keyId);

    [LoggerMessage(EventId = 1902, Level = LogLevel.Information, Message = "Refused a request to the integration API without an Authorization header")]
    public static partial void ApiKeyMissing(this ILogger logger);
}
