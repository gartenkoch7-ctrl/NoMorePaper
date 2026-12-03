using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Cancellation;
using NoMorePaper.Contracts.Contracts;

namespace NoMorePaper.Web.Client.Cancellation;

/// <summary>
/// Log events of the cancellation page and the sender settings (EventId 4870–4879 of the M6 block 4850–4899, see
/// docs/kb/telemetrie.md). Only the kind of letter, counts and fixed words: never the sender, the address, a customer
/// number or the text of a letter. Failed calls are logged by the API client as well (operation and status).
/// </summary>
internal static partial class CancellationLog
{
    [LoggerMessage(EventId = 4870, EventName = "CancellationPageLoaded", Level = LogLevel.Debug,
        Message = "The cancellation page was loaded: sender {HasSender}")]
    public static partial void CancellationPageLoaded(this ILogger logger, bool hasSender);

    [LoggerMessage(EventId = 4871, EventName = "CancellationPreviewed", Level = LogLevel.Debug,
        Message = "A {Kind} letter was previewed: {MissingCount} mandatory values missing")]
    public static partial void CancellationPreviewed(this ILogger logger, CancellationKindDto kind, int missingCount);

    [LoggerMessage(EventId = 4872, EventName = "CancellationCreated", Level = LogLevel.Information,
        Message = "A {Kind} letter was made as PDF and put on the contract")]
    public static partial void CancellationCreated(this ILogger logger, CancellationKindDto kind);

    [LoggerMessage(EventId = 4873, EventName = "CancellationBlocked", Level = LogLevel.Debug,
        Message = "Making the PDF was refused on the page: {MissingCount} mandatory values missing")]
    public static partial void CancellationBlocked(this ILogger logger, int missingCount);

    [LoggerMessage(EventId = 4874, EventName = "CancellationFailed", Level = LogLevel.Warning,
        Message = "The cancellation page's call failed: {Action}")]
    public static partial void CancellationFailed(this ILogger logger, string action);

    [LoggerMessage(EventId = 4875, EventName = "SenderSettingsSaved", Level = LogLevel.Information,
        Message = "The sender for cancellations was saved: {HasSender}")]
    public static partial void SenderSettingsSaved(this ILogger logger, bool hasSender);

    [LoggerMessage(EventId = 4876, EventName = "SenderSettingsFailed", Level = LogLevel.Warning,
        Message = "The sender settings' call failed: {Action}")]
    public static partial void SenderSettingsFailed(this ILogger logger, string action);

    [LoggerMessage(EventId = 4877, EventName = "SenderSettingsLoaded", Level = LogLevel.Debug,
        Message = "The sender settings were loaded: sender {HasSender}")]
    public static partial void SenderSettingsLoaded(this ILogger logger, bool hasSender);
}
