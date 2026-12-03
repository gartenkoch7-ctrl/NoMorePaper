using Microsoft.Extensions.Logging;

namespace NoMorePaper.Application.Integration;

/// <summary>
/// Log events of API tokens and the integration API (Application 5950–5979, docs/kb/telemetrie.md). Ids, counts
/// and fixed words only: never a token, its hash or its name.
/// </summary>
internal static partial class IntegrationLog
{
    [LoggerMessage(EventId = 5950, Level = LogLevel.Information, Message = "Account {AccountId} created API key {KeyId}; private deadlines included: {IncludesPrivate}")]
    public static partial void ApiKeyCreated(this ILogger logger, Guid accountId, Guid keyId, bool includesPrivate);

    [LoggerMessage(EventId = 5951, Level = LogLevel.Warning, Message = "Account {AccountId} could not create an API key: {Reason}")]
    public static partial void ApiKeyRefused(this ILogger logger, Guid accountId, string reason);

    [LoggerMessage(EventId = 5952, Level = LogLevel.Information, Message = "Account {AccountId} revoked API key {KeyId}")]
    public static partial void ApiKeyRevoked(this ILogger logger, Guid accountId, Guid keyId);

    [LoggerMessage(EventId = 5953, Level = LogLevel.Warning, Message = "Account {AccountId} tried to revoke API key {KeyId}, which it does not have")]
    public static partial void ApiKeyNotFound(this ILogger logger, Guid accountId, Guid keyId);

    [LoggerMessage(EventId = 5954, Level = LogLevel.Debug, Message = "API key {KeyId} of account {AccountId} used; use recorded for the hour {Hour}")]
    public static partial void ApiKeyUseRecorded(this ILogger logger, Guid keyId, Guid accountId, DateTimeOffset hour);

    [LoggerMessage(EventId = 5955, Level = LogLevel.Debug, Message = "Integration summary for account {AccountId}: {ToReview} to review, {NewDocuments} new, {Open} open and {Overdue} overdue deadlines")]
    public static partial void SummaryRead(this ILogger logger, Guid accountId, int toReview, int newDocuments, int open, int overdue);

    [LoggerMessage(EventId = 5956, Level = LogLevel.Debug, Message = "Integration deadlines for account {AccountId}: {Listed} of {Open} open deadlines belong in its reminders")]
    public static partial void DeadlinesRead(this ILogger logger, Guid accountId, int listed, int open);
}
