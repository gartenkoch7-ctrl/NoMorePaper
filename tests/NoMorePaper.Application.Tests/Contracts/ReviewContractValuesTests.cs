using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Contracts;

/// <summary>The owner checks a tariff or a meter value and hides the price hint (M6 review): who may, and what is found where.</summary>
public sealed class ReviewContractValuesTests
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly s_day = new(2026, 11, 1);

    private readonly FakeContractStore _store = new();
    private readonly FakeCurrentAccount _current = new();
    private readonly RecordingLogger<ReviewContractValues> _log = new();
    private readonly ReviewContractValues _review;
    private readonly UtilityContract _contract;
    private readonly Tariff _tariff;
    private readonly Reading _reading;

    public ReviewContractValuesTests()
    {
        _review = new ReviewContractValues(
            _store, new ContractGuard(_store, _current, new RecordingLogger<ContractGuard>()), _current, new FixedClock(s_now), _log);
        _contract = UtilityContract.Create(_current.Id, isPrivate: false, Commodity.Electricity, "Stadtwerke", null, s_now);
        var meter = Meter.Create(_contract.Id, Commodity.Electricity, Unit.KilowattHour, null, null, s_now);
        var prices = new TariffPrices(new PriceComponent(0.30m, PriceBasis.PerUnit), new PriceComponent(12m, PriceBasis.PerMonth), "EUR", true, 0.19m);
        _tariff = Tariff.Create(_contract.Id, Commodity.Electricity, s_day, null, Unit.KilowattHour, prices, null, Guid.CreateVersion7(), s_now);
        _reading = Reading.Record(meter.Id, s_day, 100m, ReadingSource.Invoice, Guid.CreateVersion7(), s_now);
        _store.AddBundle(new ContractBundle(_contract, meter, [_tariff], [_reading]));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ConfirmTariff_And_ConfirmReading_TakeAwayTheMark_AndSave()
    {
        Assert.Equal((true, true), (_tariff.NeedsReview, _reading.NeedsReview));

        Assert.Equal(ChangeOutcome.Changed, await _review.ConfirmTariffAsync(_contract.Id, _tariff.Id, Ct));
        Assert.Equal(ChangeOutcome.Changed, await _review.ConfirmReadingAsync(_contract.Id, _reading.Id, Ct));

        Assert.Equal((false, false, 2), (_tariff.NeedsReview, _reading.NeedsReview, _store.Saves));
        Assert.Equal([6110, 6111], _log.EventIds);
    }

    [Fact]
    public async Task AValueThatIsNotTheContracts_IsNotFound()
    {
        var other = _store.Add(UtilityContract.Create(_current.Id, false, Commodity.Gas, "Gas", null, s_now));

        Assert.Equal(ChangeOutcome.NotFound, await _review.ConfirmTariffAsync(other.Id, _tariff.Id, Ct));
        Assert.Equal(ChangeOutcome.NotFound, await _review.ConfirmReadingAsync(other.Id, _reading.Id, Ct));
        Assert.Equal(ChangeOutcome.NotFound, await _review.DismissPriceAlertAsync(other.Id, Guid.CreateVersion7(), Ct));
        Assert.Equal((true, true, 0), (_tariff.NeedsReview, _reading.NeedsReview, _store.Saves));
    }

    [Fact]
    public async Task AValueANewRunReplacedMeanwhile_IsNotFound_NotAServerError()
    {
        _store.SaveConflicts = true;

        Assert.Equal(ChangeOutcome.NotFound, await _review.ConfirmTariffAsync(_contract.Id, _tariff.Id, Ct));
        Assert.Equal(ChangeOutcome.NotFound, await _review.ConfirmReadingAsync(_contract.Id, _reading.Id, Ct));
    }

    [Fact]
    public async Task DismissPriceAlert_HidesIt_AndAnUnknownOneIsNotFound()
    {
        var alert = Guid.CreateVersion7();
        _store.Alerts.Add((_contract.Id, alert));

        Assert.Equal(ChangeOutcome.Changed, await _review.DismissPriceAlertAsync(_contract.Id, alert, Ct));
        Assert.Equal(ChangeOutcome.NotFound, await _review.DismissPriceAlertAsync(_contract.Id, Guid.CreateVersion7(), Ct));

        Assert.Equal([alert], _store.Dismissed);
        Assert.Equal([6112, 6107], _log.EventIds);
    }

    [Fact]
    public async Task OnlyTheOwnerMayCheck_AnotherAccountSeesASharedContract_ButAPrivateOneIsHidden()
    {
        var secret = _store.Add(UtilityContract.Create(_current.Id, isPrivate: true, Commodity.Gas, "Geheim", null, s_now));
        _current.Id = Guid.CreateVersion7();

        Assert.Equal(ChangeOutcome.Forbidden, await _review.ConfirmTariffAsync(_contract.Id, _tariff.Id, Ct));
        Assert.Equal(ChangeOutcome.Forbidden, await _review.DismissPriceAlertAsync(_contract.Id, Guid.CreateVersion7(), Ct));
        Assert.Equal(ChangeOutcome.NotFound, await _review.ConfirmReadingAsync(secret.Id, _reading.Id, Ct));
        _current.Exists = false;
        Assert.Equal(ChangeOutcome.AccountGone, await _review.ConfirmTariffAsync(_contract.Id, _tariff.Id, Ct));
        Assert.Equal((true, 0), (_tariff.NeedsReview, _store.Saves));
    }
}
