using NoMorePaper.Application.Contracts;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Contracts;

/// <summary>The contracts list: what the account sees, in which order, and the cost overview over it.</summary>
public sealed class ListContractsTests
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeContractStore _store = new();
    private readonly FakeCurrentAccount _current = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ListAsync_ShowsOwnAndSharedContracts_SuggestionsFirst_ThenByProvider()
    {
        _store.Add(Contract(_current.Id, "Zeta Strom", false));
        _store.Add(Contract(Guid.CreateVersion7(), "Alpha Gas", false, Commodity.Gas));
        _store.Add(Contract(Guid.CreateVersion7(), "Geheim", true));
        _store.Add(UtilityContract.Suggest(_current.Id, false, Commodity.Water, "Wasserwerk", null, s_now));

        var list = await new ListContracts(_store, _current, new FixedClock(s_now)).ListAsync(Ct);

        Assert.Equal(["Wasserwerk", "Alpha Gas", "Zeta Strom"], list.Contracts.Select(view => view.Contract.Provider));
        Assert.Equal([true, false, true], list.Contracts.Select(view => view.CanEdit));
    }

    [Fact]
    public void CostOverview_SumsByCommodityAndYear_AndSkipsSuggestions()
    {
        var owner = Guid.CreateVersion7();
        var first = WithPrepayment(owner, "A", Commodity.Electricity, 100m);
        var second = WithPrepayment(owner, "B", Commodity.Electricity, 50m);
        var suggestion = UtilityContract.Suggest(owner, false, Commodity.Gas, "C", null, s_now);
        suggestion.SetCosts(new Money(10m, "EUR"), null, s_now);
        ContractBundle[] bundles = [Bundle(first), Bundle(second), Bundle(suggestion)];

        var lines = CostOverview.From(bundles, new DateOnly(2026, 12, 3));

        Assert.Equal([new CostLine(Commodity.Electricity, 2026, new Money(1800m, "EUR"), Estimated: true)], lines);
    }

    [Fact]
    public void ContractViews_PickTheTariffThatBeganLast_AndLetOnlyTheOwnerEdit()
    {
        var owner = Guid.CreateVersion7();
        var contract = Contract(owner, "A", false);
        var prices = new TariffPrices(new PriceComponent(0.3m, PriceBasis.PerUnit), new PriceComponent(10m, PriceBasis.PerMonth), "EUR", true, null);
        var old = Tariff.Create(contract.Id, Commodity.Electricity, new DateOnly(2026, 1, 1), null, Unit.KilowattHour, prices, null, null, s_now);
        var current = Tariff.Create(contract.Id, Commodity.Electricity, new DateOnly(2026, 7, 1), null, Unit.KilowattHour, prices, null, null, s_now);
        var bundle = new ContractBundle(contract, null, [old, current], []);

        var mine = ContractViews.Of(bundle, owner, new DateOnly(2026, 12, 3));
        var theirs = ContractViews.Of(bundle, Guid.CreateVersion7(), new DateOnly(2026, 12, 3));

        Assert.Equal((current, true, false), (mine.CurrentTariff, mine.CanEdit, theirs.CanEdit));
    }

    private static UtilityContract Contract(Guid owner, string provider, bool isPrivate, Commodity commodity = Commodity.Electricity) =>
        UtilityContract.Create(owner, isPrivate, commodity, provider, null, s_now);

    private static UtilityContract WithPrepayment(Guid owner, string provider, Commodity commodity, decimal monthly)
    {
        var contract = Contract(owner, provider, false, commodity);
        contract.SetTerm(new ContractTerm(new DateOnly(2026, 1, 1), 12, 12), null, s_now);
        contract.SetCosts(new Money(monthly, "EUR"), null, s_now);
        return contract;
    }

    private static ContractBundle Bundle(UtilityContract contract) => new(contract, null, [], []);
}
