using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Classification;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Deadlines;

/// <summary>
/// Somebody who may edit a document adds a deadline to it by hand. It counts as confirmed from the start
/// (<see cref="DeadlineSource.Manual"/>). A document the account may not see is "not found"; one it sees but may not edit is "forbidden".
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

        var deadline = Deadline.CreateManual(documentId, edit.Kind, edit.DueDate, edit.DueTime, edit.What, time.GetUtcNow());
        await deadlines.AddAsync(deadline, cancellationToken).ConfigureAwait(false);
        await documents.SaveAsync(cancellationToken).ConfigureAwait(false);
        logger.DeadlineAdded(deadline.Id, documentId, current.Id, deadline.Kind);

        // Read back like any view; a document turned private or thrown away meanwhile hides it like one never seen.
        var view = await deadlines.GetAsync(deadline.Id, current.Id, cancellationToken).ConfigureAwait(false);
        return view is null ? new AddedDeadline(ChangeOutcome.NotFound, null) : new AddedDeadline(ChangeOutcome.Changed, view);
    }
}
