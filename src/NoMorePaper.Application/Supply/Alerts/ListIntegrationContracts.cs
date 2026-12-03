using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Application.Integration;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Contracts.Costs;

namespace NoMorePaper.Application.Supply.Alerts;

/// <summary>
/// The active contracts for the integration API (M6 track G): what the token's account sees, without its private contracts
/// unless the token includes them, like the deadlines (F13). Other accounts' private contracts are never seen.
/// </summary>
public sealed class ListIntegrationContracts(IContractStore contracts, TimeProvider time, ILogger<ListIntegrationContracts> logger)
{
    public async Task<IReadOnlyList<IntegrationContract>> ListAsync(ApiTokenIdentity who, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(who);
        // The host's local day, like the other v1 endpoints.
        var today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        var bundles = await contracts.ListVisibleAsync(who.AccountId, cancellationToken).ConfigureAwait(false);
        var listed = bundles
            .Where(bundle => bundle.Contract.State == ContractState.Active && (who.IncludePrivate || !bundle.Contract.IsPrivate))
            .Select(bundle => Of(bundle, who.AccountId, today))
            .ToList();
        logger.IntegrationContractsListed(who.AccountId, listed.Count);
        return listed;
    }

    private static IntegrationContract Of(ContractBundle bundle, Guid accountId, DateOnly today)
    {
        var view = ContractViews.Of(bundle, accountId, today);
        var contract = bundle.Contract;
        var year = YearCostCalculator.Years(contract, bundle.Meter, bundle.Tariffs, bundle.Readings, today).FirstOrDefault(found => found.Year == today.Year);
        var tariff = view.CurrentTariff;
        decimal? price = tariff is null ? null
            : decimal.Round(tariff.WorkingPrice.Amount * tariff.Prices.GrossFactor, Domain.Supply.PriceComponent.MaxDecimalPlaces, MidpointRounding.AwayFromZero);
        return new IntegrationContract(
            contract.Id,
            contract.Commodity,
            contract.Provider,
            price,
            tariff?.Unit,
            tariff?.Currency,
            year?.Cost,
            year?.Estimated ?? false,
            view.NextCancellation?.LastDay);
    }
}
