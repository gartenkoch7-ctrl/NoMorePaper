using Microsoft.Extensions.Logging;

namespace NoMorePaper.Web.Client.Accounts;

/// <summary>
/// Log events of the access keys card (EventId range 4250–4279, see docs/kb/telemetrie.md). Only counts, flags
/// and operation names: never the key itself, its name or an id.
/// </summary>
internal static partial class ApiTokensLog
{
    [LoggerMessage(EventId = 4250, EventName = "ApiTokensLoaded", Level = LogLevel.Information,
        Message = "Access keys loaded: {Count}")]
    public static partial void ApiTokensLoaded(this ILogger logger, int count);

    [LoggerMessage(EventId = 4251, EventName = "ApiTokenCreated", Level = LogLevel.Information,
        Message = "Access key created, private deadlines included: {IncludePrivate}")]
    public static partial void ApiTokenCreated(this ILogger logger, bool includePrivate);

    [LoggerMessage(EventId = 4252, EventName = "ApiTokenRevoked", Level = LogLevel.Information,
        Message = "Access key revoked")]
    public static partial void ApiTokenRevoked(this ILogger logger);

    [LoggerMessage(EventId = 4253, EventName = "ApiTokenCallFailed", Level = LogLevel.Warning,
        Message = "Access key call {Operation} failed")]
    public static partial void ApiTokenCallFailed(this ILogger logger, string operation);

    [LoggerMessage(EventId = 4254, EventName = "ApiTokenCopied", Level = LogLevel.Debug,
        Message = "Access key copied to the clipboard")]
    public static partial void ApiTokenCopied(this ILogger logger);

    [LoggerMessage(EventId = 4255, EventName = "ApiTokenCopyFailed", Level = LogLevel.Warning,
        Message = "Copying the access key failed: {ExceptionType}")]
    public static partial void ApiTokenCopyFailed(this ILogger logger, string exceptionType);

    [LoggerMessage(EventId = 4256, EventName = "ApiTokenSecretDismissed", Level = LogLevel.Debug,
        Message = "The one-time display of an access key was dropped because another key was revoked")]
    public static partial void ApiTokenSecretDismissed(this ILogger logger);
}
