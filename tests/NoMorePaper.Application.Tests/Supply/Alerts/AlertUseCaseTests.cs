using Microsoft.Extensions.Logging.Abstractions;
using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Application.Integration;
using NoMorePaper.Application.Supply.Alerts;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Application.Tests.Contracts;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Supply.Alerts;

/// <summary>The settings of the account, the notes of one contract and the contracts for Home Assistant.</summary>
public sealed class AlertUseCaseTests
{
    private readonly FakeContractStore _contracts = new();
    private readonly FakeAlertSettingsStore _settings = new();
    private readonly FakeCurrentAccount _current = new();
    private readonly FixedClock _clock = new(AlertSamples.Now);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private AccountAlertSettings Settings() => new(_settings, _current, _clock, NullLogger<AccountAlertSettings>.Instance);

    private GetContractAlerts Alerts() => new(_contracts, _settings, _current, _clock, NullLogger<GetContractAlerts>.Instance);

    private ListIntegrationContracts Listed() => new(_contracts, _clock, NullLogger<ListIntegrationContracts>.Instance);

    [Fact]
    public async Task Settings_WithoutAnySaved_AreTheFactorySettings()
    {
        Assert.Equal(new AlertSettings(true, true, true, 3m, 0.25m), await Settings().GetAsync(Ct));
    }

    [Fact]
    public async Task Settings_AreSavedPerAccount()
    {
        var chosen = new AlertSettings(false, true, false, 4.5m, 0.40m);

        var outcome = await Settings().SaveAsync(chosen, Ct);

        Assert.Equal(ChangeOutcome.Changed, outcome);
        Assert.Equal(chosen, await Settings().GetAsync(Ct));
        Assert.Equal(AlertSettings.Default, await _settings.GetAsync(Guid.CreateVersion7(), Ct));
    }

    [Theory]
    [InlineData(1.0, 0.25)]
    [InlineData(101, 0.25)]
    [InlineData(3, 0)]
    [InlineData(3, 5.01)]
    [InlineData(3.123, 0.25)]
    [InlineData(3, 0.255)]
    public async Task Settings_OutOfRange_AreRefused_AndNothingIsSaved(double factor, double fraction)
    {
        var outcome = await Settings().SaveAsync(new AlertSettings(true, true, true, (decimal)factor, (decimal)fraction), Ct);

        Assert.Equal(ChangeOutcome.Invalid, outcome);
        Assert.Equal(0, _settings.Saves);
    }

    [Fact]
    public async Task Settings_OfARemovedAccount_AreNotSaved()
    {
        _current.Exists = false;

        Assert.Equal(ChangeOutcome.AccountGone, await Settings().SaveAsync(AlertSettings.Default, Ct));
        Assert.Equal(0, _settings.Saves);
    }

    [Fact]
    public async Task Alerts_FollowTheAccountsSettings()
    {
        var bundle = AlertSamples.WithBillOf2025(_current.Id, 150m);
        _contracts.AddBundle(bundle);
        _contracts.PriceAlert = new PriceAlertView(Guid.CreateVersion7(), bundle.Contract.Id, new DateOnly(2026, 4, 1), 0.3m, 0.33m, null, null, null, "EUR", null, null);

        var all = await Alerts().GetAsync(bundle.Contract.Id, Ct);
        await Settings().SaveAsync(AlertSettings.Default with { PriceIncrease = false, Prepayment = false }, Ct);
        var none = await Alerts().GetAsync(bundle.Contract.Id, Ct);

        Assert.Equal([AlertKind.PriceIncrease, AlertKind.PrepaymentTooHigh], all!.Select(alert => alert.Kind));
        Assert.Empty(none!);
    }

    [Fact]
    public async Task Alerts_OfAContractTheAccountDoesNotSee_AreNull()
    {
        var foreign = AlertSamples.WithBillOf2025(Guid.CreateVersion7(), 150m);
        _contracts.AddBundle(foreign with { Contract = AlertSamples.Contract(Guid.CreateVersion7(), isPrivate: true) });

        Assert.Null(await Alerts().GetAsync(_contracts.Contracts[0].Id, Ct));
        Assert.Null(await Alerts().GetAsync(Guid.CreateVersion7(), Ct));
    }

    [Fact]
    public async Task IntegrationContracts_ListActiveContracts_WithPriceYearCostAndCancellation()
    {
        var contract = AlertSamples.Contract(_current.Id, monthlyPrepayment: 100m, term: new ContractTerm(new DateOnly(2026, 1, 1), 12, 12));
        contract.SetTerm(new ContractTerm(new DateOnly(2026, 1, 1), 12, 12), new NoticePeriod(1, NoticeUnit.Months), AlertSamples.Now);
        var tariff = AlertSamples.Tariff(contract.Id, new DateOnly(2026, 1, 1), 0.30m);
        _contracts.AddBundle(new ContractBundle(contract, null, [tariff], []));

        var listed = await Listed().ListAsync(new ApiTokenIdentity(Guid.CreateVersion7(), _current.Id, false), Ct);

        var found = Assert.Single(listed);
        Assert.Equal((contract.Id, Commodity.Electricity, 0.3m, Unit.KilowattHour, "EUR"), (found.Id, found.Commodity, found.CurrentPrice, found.PriceUnit, found.PriceCurrency));
        Assert.True(found.YearCostEstimated);
        Assert.Equal(1200m, found.YearCost!.Value);
        Assert.Equal(contract.NextCancellationDate(AlertSamples.Today), found.CancellationDate);
        Assert.NotNull(found.CancellationDate);
    }

    [Fact]
    public async Task IntegrationContracts_LeaveOutSuggestions_EndedOnes_AndPrivateOnesUnlessTheTokenIncludesThem()
    {
        var shown = AlertSamples.Contract(_current.Id);
        var hidden = AlertSamples.Contract(_current.Id, isPrivate: true);
        var ended = AlertSamples.Contract(_current.Id);
        ended.End(new DateOnly(2026, 1, 31), AlertSamples.Now);
        var foreignPrivate = AlertSamples.Contract(Guid.CreateVersion7(), isPrivate: true);
        foreach (var contract in new[] { shown, hidden, ended, foreignPrivate, UtilityContract.Suggest(_current.Id, false, Commodity.Gas, "V", null, AlertSamples.Now) })
        {
            _contracts.AddBundle(new ContractBundle(contract, null, [], []));
        }

        var without = await Listed().ListAsync(new ApiTokenIdentity(Guid.CreateVersion7(), _current.Id, false), Ct);
        var with = await Listed().ListAsync(new ApiTokenIdentity(Guid.CreateVersion7(), _current.Id, true), Ct);

        Assert.Equal([shown.Id], without.Select(found => found.Id));
        Assert.Equal(new[] { shown.Id, hidden.Id }.Order(), with.Select(found => found.Id).Order());
    }

    [Fact]
    public async Task IntegrationContracts_WithoutTariffOrCosts_HaveNoFigures()
    {
        _contracts.AddBundle(new ContractBundle(AlertSamples.Contract(_current.Id), null, [], []));

        var found = Assert.Single(await Listed().ListAsync(new ApiTokenIdentity(Guid.CreateVersion7(), _current.Id, false), Ct));

        Assert.Equal((null, null, null, null, false, null), (found.CurrentPrice, found.PriceUnit, found.PriceCurrency, found.YearCost, found.YearCostEstimated, found.CancellationDate));
    }
}
