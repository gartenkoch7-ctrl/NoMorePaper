using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Deadlines;

namespace NoMorePaper.Application.Contracts;

/// <summary>
/// The contracts page: every contract the signed-in account sees (own and not private), suggestions first, then by
/// provider, and the cost overview over the confirmed ones (ADR-0014).
/// </summary>
public sealed class ListContracts(IContractStore contracts, ICurrentAccount current, TimeProvider time)
{
    public async Task<ContractList> ListAsync(CancellationToken cancellationToken)
    {
        var today = DeadlineClock.Today(time.GetUtcNow());
        var bundles = await contracts.ListVisibleAsync(current.Id, cancellationToken).ConfigureAwait(false);
        var views = bundles
            .Select(bundle => ContractViews.Of(bundle, current.Id, today))
            .OrderBy(view => view.Contract.State == Domain.Contracts.ContractState.Suggested ? 0 : 1)
            .ThenBy(view => view.Contract.Provider, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(view => view.Contract.Id)
            .ToList();
        return new ContractList(views, CostOverview.From(bundles, today));
    }
}
