using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Classification;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Deadlines;

/// <summary>
/// Log events of the deadline use cases (Application 5830–5845, docs/kb/telemetrie.md). Ids, kinds, counts and
/// fixed words only: never what is to be done, dates, amounts, titles or names.
/// </summary>
internal static partial class DeadlineLog
{
    [LoggerMessage(EventId = 5830, Level = LogLevel.Information, Message = "Account {AccountId} confirmed deadline {DeadlineId} of document {DocumentId}")]
    public static partial void DeadlineConfirmed(this ILogger logger, Guid deadlineId, Guid documentId, Guid accountId);

    [LoggerMessage(EventId = 5831, Level = LogLevel.Information, Message = "Account {AccountId} dismissed deadline {DeadlineId} of document {DocumentId}")]
    public static partial void DeadlineDismissed(this ILogger logger, Guid deadlineId, Guid documentId, Guid accountId);

    [LoggerMessage(EventId = 5832, Level = LogLevel.Information, Message = "Account {AccountId} checked off deadline {DeadlineId} of document {DocumentId}")]
    public static partial void DeadlineDone(this ILogger logger, Guid deadlineId, Guid documentId, Guid accountId);

    [LoggerMessage(EventId = 5833, Level = LogLevel.Information, Message = "Account {AccountId} reopened deadline {DeadlineId} of document {DocumentId}")]
    public static partial void DeadlineReopened(this ILogger logger, Guid deadlineId, Guid documentId, Guid accountId);

    [LoggerMessage(EventId = 5834, Level = LogLevel.Information, Message = "Account {AccountId} changed deadline {DeadlineId} of document {DocumentId} to kind {Kind}")]
    public static partial void DeadlineChanged(this ILogger logger, Guid deadlineId, Guid documentId, Guid accountId, DeadlineKind kind);

    [LoggerMessage(EventId = 5835, Level = LogLevel.Information, Message = "Account {AccountId} added deadline {DeadlineId} of kind {Kind} to document {DocumentId}")]
    public static partial void DeadlineAdded(this ILogger logger, Guid deadlineId, Guid documentId, Guid accountId, DeadlineKind kind);

    [LoggerMessage(EventId = 5836, Level = LogLevel.Warning, Message = "Account {AccountId} was refused ({Outcome}): {Action} on deadline {DeadlineId}")]
    public static partial void DeadlineChangeRefused(this ILogger logger, Guid accountId, ChangeOutcome outcome, string action, Guid deadlineId);

    [LoggerMessage(EventId = 5837, Level = LogLevel.Information, Message = "Account {AccountId} set the handling of {KindCount} deadline kinds")]
    public static partial void DeadlineSettingsChanged(this ILogger logger, Guid accountId, int kindCount);

    [LoggerMessage(EventId = 5838, Level = LogLevel.Warning, Message = "Account {AccountId} was refused ({Outcome}): change of the deadline settings")]
    public static partial void DeadlineSettingsRefused(this ILogger logger, Guid accountId, ChangeOutcome outcome);

    [LoggerMessage(EventId = 5839, Level = LogLevel.Information, Message = "Account {AccountId} added a deadline of kind {Kind} that document {DocumentId} had recognized just so: deadline {DeadlineId} confirmed instead")]
    public static partial void DeadlineAddedAsConfirmation(this ILogger logger, Guid deadlineId, Guid documentId, Guid accountId, DeadlineKind kind);
}
