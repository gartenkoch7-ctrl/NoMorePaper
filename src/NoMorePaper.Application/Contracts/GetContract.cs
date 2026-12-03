using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Domain.Contracts.Costs;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Contracts;

/// <summary>One contract with its documents, consumption and cost per year, price increase and cancellation deadline.</summary>
public sealed class GetContract(IContractStore contracts, IDeadlineStore deadlines, ICurrentAccount current, TimeProvider time)
{
    /// <returns>The contract, or <c>null</c> if it does not exist or the account may not see it.</returns>
    public async Task<ContractDetail?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var bundle = await contracts.GetAsync(id, current.Id, cancellationToken).ConfigureAwait(false);
        if (bundle is null)
        {
            return null;
        }

        var today = DeadlineClock.Today(time.GetUtcNow());
        var view = ContractViews.Of(bundle, current.Id, today);
        var documents = await contracts.DocumentsAsync(id, current.Id, cancellationToken).ConfigureAwait(false);
        var alert = await contracts.OpenPriceAlertAsync(id, cancellationToken).ConfigureAwait(false);
        var years = YearCostCalculator.Years(bundle.Contract, bundle.Meter, bundle.Tariffs, bundle.Readings, today);
        var deadlineId = view.NextCancellation is { } window
            ? await FindCancellationDeadlineAsync(documents, window.LastDay, cancellationToken).ConfigureAwait(false)
            : null;
        return new ContractDetail(view, documents, years, alert, deadlineId);
    }

    // A deadline "Kündigung" due on the last day, still open, on any of the contract's documents.
    private async Task<Guid?> FindCancellationDeadlineAsync(IReadOnlyList<ContractDocumentView> documents, DateOnly lastDay, CancellationToken cancellationToken)
    {
        foreach (var document in documents)
        {
            var found = await deadlines.ForDocumentAsync(document.DocumentId, current.Id, cancellationToken).ConfigureAwait(false);
            var match = found?.FirstOrDefault(view => view.Deadline.Kind == DeadlineKind.Cancellation
                && view.Deadline.State == DeadlineState.Open && view.Deadline.DueDate == lastDay);
            if (match is not null)
            {
                return match.Deadline.Id;
            }
        }

        return null;
    }
}
