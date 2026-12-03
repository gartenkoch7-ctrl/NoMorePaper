using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Classification;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Deadlines;

/// <summary>
/// Somebody who may edit a document adds a deadline to it by hand. It counts as confirmed from the start
/// (<see cref="DeadlineSource.Manual"/>). A document the account may not see is "not found"; one it sees but may not edit is "forbidden".
/// When the document has exactly this deadline open as recognized automatically, that one is confirmed instead (it
/// keeps its source and amount) and is the answer (docs/kb/fristen.md).
/// </summary>
public sealed class AddDeadline(
    IDeadlineStore deadlines, IDocumentFieldsStore documents, ICurrentAccount current, TimeProvider time, ILogger<AddDeadline> logger)
{
    private const string Action = "add-deadline";

    public async Task<AddedDeadline> AddAsync(Guid documentId, DeadlineEdit edit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(edit);

        // Checked before the document is looked up: the answer must not depend on whether it exists.
        if (!DeadlineEditCheck.IsValid(edit))
        {
            logger.DeadlineChangeRefused(current.Id, ChangeOutcome.Invalid, Action, Guid.Empty);
            return new AddedDeadline(ChangeOutcome.Invalid, null);
        }

        var (document, outcome) = await DocumentChangeGuard.LoadAsync(
            documents, current, logger, documentId, Action, found => found.CanEdit(current.Id), cancellationToken).ConfigureAwait(false);
        if (document is null)
        {
            return new AddedDeadline(outcome, null);
        }

        // Read under the document's lock, the order of the deadline stage. Somebody who adds exactly what the
        // recognition already put down (open, not confirmed yet; same kind, day, time and description) means that
        // one: a second would be a second calendar event, so it is confirmed instead, with the description as
        // entered. Anything that differs may be another matter on that day and is added, so nothing entered or
        // recognized is lost.
        var existing = await deadlines.FindOfDocumentAsync(documentId, cancellationToken).ConfigureAwait(false);
        var deadline = existing
            .Where(other => other.IsAutomatic && other.State == DeadlineState.Open && other.Kind == edit.Kind
                && other.DueDate == edit.DueDate && other.DueTime == edit.DueTime && SaysTheSame(edit.What, other.What))
            .MinBy(other => other.Id);
        var now = time.GetUtcNow();
        if (deadline is null)
        {
            deadline = Deadline.CreateManual(documentId, edit.Kind, edit.DueDate, edit.DueTime, edit.What, now);
            await deadlines.AddAsync(deadline, cancellationToken).ConfigureAwait(false);
            await documents.SaveAsync(cancellationToken).ConfigureAwait(false);
            logger.DeadlineAdded(deadline.Id, documentId, current.Id, deadline.Kind);
        }
        else
        {
            deadline.Change(deadline.Kind, deadline.DueDate, deadline.DueTime, edit.What, now);
            await documents.SaveAsync(cancellationToken).ConfigureAwait(false);
            logger.DeadlineAddedAsConfirmation(deadline.Id, documentId, current.Id, deadline.Kind);
        }

        // Read back like any view; a document turned private or thrown away meanwhile hides it like one never seen.
        var view = await deadlines.GetAsync(deadline.Id, current.Id, cancellationToken).ConfigureAwait(false);
        return view is null ? new AddedDeadline(ChangeOutcome.NotFound, null) : new AddedDeadline(ChangeOutcome.Changed, view);
    }

    // Both without a description, or the same one (case aside); a description on one side only may be another matter.
    private static bool SaysTheSame(string? entered, string? recognized) =>
        string.IsNullOrWhiteSpace(entered) ? recognized is null : string.Equals(entered.Trim(), recognized, StringComparison.OrdinalIgnoreCase);
}
