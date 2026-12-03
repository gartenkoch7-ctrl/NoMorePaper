using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Contracts;

/// <summary>
/// The owner of a contract has its next cancellation date entered as a deadline "Kündigung" (ADR-0014, M5). A deadline
/// belongs to a document, so it goes onto the newest document of the contract the account may edit; without one there
/// is no place for it (<see cref="ChangeOutcome.Conflict"/>), as without a known next cancellation. Asked again for the
/// same date, it adds nothing and answers with the open deadline there is.
/// </summary>
public sealed class SetCancellationDeadline(
    IContractStore contracts,
    IContractGuard guard,
    IDeadlineStore deadlines,
    IDocumentFieldsStore documents,
    ICurrentAccount current,
    TimeProvider time,
    ILogger<SetCancellationDeadline> logger)
{
    private const string Action = "set-cancellation-deadline";

    public async Task<AddedDeadline> SetAsync(Guid contractId, CancellationToken cancellationToken)
    {
        var (contract, outcome) = await guard.LoadAsync(contractId, Action, cancellationToken).ConfigureAwait(false);
        if (contract is null)
        {
            return new AddedDeadline(outcome, null);
        }

        var now = time.GetUtcNow();
        var window = contract.NextCancellation(DeadlineClock.Today(now));
        var linked = await contracts.DocumentsAsync(contractId, current.Id, cancellationToken).ConfigureAwait(false);
        if (window is null || linked.Count == 0)
        {
            return Refused(ChangeOutcome.Conflict, contractId);
        }

        // One query however many documents the contract has.
        var onContract = await deadlines.ForDocumentsAsync([.. linked.Select(document => document.DocumentId)], current.Id, cancellationToken).ConfigureAwait(false);
        var existing = onContract.FirstOrDefault(view => view.Deadline.Kind == DeadlineKind.Cancellation
            && view.Deadline.State == DeadlineState.Open && view.Deadline.DueDate == window.LastDay);
        if (existing is not null)
        {
            logger.CancellationDeadlineExists(existing.Deadline.Id, contractId, current.Id);
            return new AddedDeadline(ChangeOutcome.Changed, existing);
        }

        // The newest document the account may edit; FindVisibleAsync locks it, as every change of a document's deadlines does.
        foreach (var document in linked)
        {
            var found = await documents.FindVisibleAsync(document.DocumentId, current.Id, cancellationToken).ConfigureAwait(false);
            if (found is null || !found.CanEdit(current.Id))
            {
                continue;
            }

            var what = contract.Provider.Length > Deadline.MaxWhatLength ? contract.Provider[..Deadline.MaxWhatLength] : contract.Provider;
            var deadline = Deadline.CreateManual(document.DocumentId, DeadlineKind.Cancellation, window.LastDay, null, what, now);
            await deadlines.AddAsync(deadline, cancellationToken).ConfigureAwait(false);
            await documents.SaveAsync(cancellationToken).ConfigureAwait(false);
            logger.CancellationDeadlineAdded(deadline.Id, contractId, document.DocumentId, current.Id);
            var view = await deadlines.GetAsync(deadline.Id, current.Id, cancellationToken).ConfigureAwait(false);
            return view is null ? new AddedDeadline(ChangeOutcome.NotFound, null) : new AddedDeadline(ChangeOutcome.Changed, view);
        }

        // Documents are on the contract, but none the account may edit: no place for the deadline.
        return Refused(ChangeOutcome.Conflict, contractId);
    }

    private AddedDeadline Refused(ChangeOutcome outcome, Guid contractId)
    {
        logger.ContractChangeRefused(current.Id, outcome, Action, contractId);
        return new AddedDeadline(outcome, null);
    }
}
