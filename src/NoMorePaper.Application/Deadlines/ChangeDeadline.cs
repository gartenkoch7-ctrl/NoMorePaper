using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Classification;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Deadlines;

/// <summary>
/// Somebody who may edit a document confirms, dismisses, checks off, reopens or changes one of its deadlines.
/// The document is locked first and the deadline read after it, the order of the deadline stage, so a
/// confirmation is never replaced by a recognition that finishes at the same time. A deadline of a document the
/// account may not see is "not found"; one it sees but may not edit is "forbidden"; a step that does not fit the
/// state (e.g. confirming a dismissed deadline) is a conflict.
/// </summary>
public sealed class ChangeDeadline(
    IDeadlineStore deadlines, IDocumentFieldsStore documents, ICurrentAccount current, TimeProvider time, ILogger<ChangeDeadline> logger)
{
    public Task<ChangeOutcome> ConfirmAsync(Guid id, CancellationToken cancellationToken) =>
        ApplyAsync(
            id, "confirm-deadline", (deadline, at) => deadline.Confirm(at),
            deadline => logger.DeadlineConfirmed(id, deadline.DocumentId, current.Id), cancellationToken);

    public Task<ChangeOutcome> DismissAsync(Guid id, CancellationToken cancellationToken) =>
        ApplyAsync(
            id, "dismiss-deadline", (deadline, at) => deadline.Dismiss(at),
            deadline => logger.DeadlineDismissed(id, deadline.DocumentId, current.Id), cancellationToken);

    public Task<ChangeOutcome> MarkDoneAsync(Guid id, CancellationToken cancellationToken) =>
        ApplyAsync(
            id, "check-off-deadline", (deadline, at) => deadline.MarkDone(current.Id, at),
            deadline => logger.DeadlineDone(id, deadline.DocumentId, current.Id), cancellationToken);

    public Task<ChangeOutcome> ReopenAsync(Guid id, CancellationToken cancellationToken) =>
        ApplyAsync(
            id, "reopen-deadline", (deadline, at) => deadline.Reopen(at),
            deadline => logger.DeadlineReopened(id, deadline.DocumentId, current.Id), cancellationToken);

    /// <summary>Sets kind, date, time and description; the deadline then counts as confirmed.</summary>
    public async Task<ChangeOutcome> ChangeAsync(Guid id, DeadlineEdit edit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(edit);

        // Checked before the deadline is looked up: the answer must not depend on whether it exists.
        if (!DeadlineEditCheck.IsValid(edit))
        {
            logger.DeadlineChangeRefused(current.Id, ChangeOutcome.Invalid, "change-deadline", id);
            return ChangeOutcome.Invalid;
        }

        return await ApplyAsync(
            id, "change-deadline", (deadline, at) => deadline.Change(edit.Kind, edit.DueDate, edit.DueTime, edit.What, at),
            deadline => logger.DeadlineChanged(id, deadline.DocumentId, current.Id, deadline.Kind), cancellationToken).ConfigureAwait(false);
    }

    private async Task<ChangeOutcome> ApplyAsync(
        Guid id, string action, Action<Deadline, DateTimeOffset> apply, Action<Deadline> logDone, CancellationToken cancellationToken)
    {
        var documentId = await deadlines.FindDocumentIdAsync(id, current.Id, cancellationToken).ConfigureAwait(false);
        if (documentId is null)
        {
            return await RefuseUnseenAsync(id, action, cancellationToken).ConfigureAwait(false);
        }

        var (document, outcome) = await DocumentChangeGuard.LoadAsync(
            documents, current, logger, documentId.Value, action, found => found.CanEdit(current.Id), cancellationToken).ConfigureAwait(false);
        if (document is null)
        {
            return outcome;
        }

        // Read under the document's lock: what the deadline stage replaced meanwhile is gone, not stale.
        var deadline = await deadlines.FindAsync(id, cancellationToken).ConfigureAwait(false);
        if (deadline is null)
        {
            logger.DeadlineChangeRefused(current.Id, ChangeOutcome.NotFound, action, id);
            return ChangeOutcome.NotFound;
        }

        try
        {
            apply(deadline, time.GetUtcNow());
        }
        catch (InvalidOperationException)
        {
            logger.DeadlineChangeRefused(current.Id, ChangeOutcome.Conflict, action, id);
            return ChangeOutcome.Conflict;
        }
        catch (ArgumentException)
        {
            logger.DeadlineChangeRefused(current.Id, ChangeOutcome.Invalid, action, id);
            return ChangeOutcome.Invalid;
        }

        await documents.SaveAsync(cancellationToken).ConfigureAwait(false);
        logDone(deadline);
        return ChangeOutcome.Changed;
    }

    // No deadline the account sees: "not found", unless the account itself is gone (its session is over).
    private async Task<ChangeOutcome> RefuseUnseenAsync(Guid id, string action, CancellationToken cancellationToken)
    {
        if (!await current.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            logger.AccountGone(current.Id, action);
            return ChangeOutcome.AccountGone;
        }

        logger.DeadlineChangeRefused(current.Id, ChangeOutcome.NotFound, action, id);
        return ChangeOutcome.NotFound;
    }
}
