using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Domain.Tests.Supply;

public sealed class TariffTests
{
    private static readonly DateTimeOffset s_at = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid s_contract = Guid.CreateVersion7();
    private static readonly BillingPeriod s_year = new(new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31));
    private static readonly TariffPrices s_gross = Prices(0.312m, 14.50m, includesVat: true, vatRate: null);

    [Fact]
    public void EffectivePrice_IncludesTheBasePrice()
    {
        // 3 000 kWh × 0.312 + 12 × 14.50 = 1 110 EUR → 0.37 EUR per kWh.
        Assert.Equal(0.37m, s_gross.EffectivePricePerUnit(3000m, s_year));
        Assert.Equal(new Money(1110m, "EUR"), s_gross.Cost(3000m, s_year));
    }

    [Fact]
    public void NetPrices_BecomeGross_WithTheVatRate()
    {
        var net = Prices(0.25m, 10m, includesVat: false, vatRate: 0.19m);

        // (2 000 × 0.25 + 120) × 1.19 = 737.80 EUR → 0.3689 EUR per kWh.
        Assert.Equal((1.19m, new Money(737.80m, "EUR")), (net.GrossFactor, net.Cost(2000m, s_year)));
        Assert.Equal(0.3689m, net.EffectivePricePerUnit(2000m, s_year));
        Assert.Equal(1m, Prices(0.25m, 10m, includesVat: true, vatRate: 0.19m).GrossFactor);
    }

    [Fact]
    public void Rounding_IsHalfAwayFromZero_ToAHundredthCent_AndToCents()
    {
        var tiny = Prices(0.00005m, 0m, includesVat: true, vatRate: null);
        var day = new BillingPeriod(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 1));

        Assert.Equal(0.0001m, tiny.EffectivePricePerUnit(1m, day));
        Assert.Equal(new Money(0.01m, "EUR"), Prices(0.005m, 0m, includesVat: true, vatRate: null).Cost(1m, day));
        Assert.Equal(0.4333m, Prices(0.1m, 1m, includesVat: true, vatRate: null, PriceBasis.PerYear).EffectivePricePerUnit(3m, s_year));
    }

    [Fact]
    public void WithoutConsumption_ThereIsNoPricePerUnit_ButTheBasePriceCosts()
    {
        Assert.Null(s_gross.EffectivePricePerUnit(0m, s_year));
        Assert.Equal(new Money(174m, "EUR"), s_gross.Cost(0m, s_year));
        Assert.Throws<ArgumentOutOfRangeException>(() => s_gross.EffectivePricePerUnit(-1m, s_year));
        Assert.Throws<ArgumentOutOfRangeException>(() => s_gross.Cost(-1m, s_year));
    }

    [Fact]
    public void Prices_RejectWhatDoesNotFit()
    {
        var perUnit = new PriceComponent(0.3m, PriceBasis.PerUnit);
        var perMonth = new PriceComponent(10m, PriceBasis.PerMonth);

        Assert.Throws<ArgumentException>(() => new TariffPrices(perMonth, perMonth, "EUR", true, null));
        Assert.Throws<ArgumentException>(() => new TariffPrices(perUnit, perUnit, "EUR", true, null));
        Assert.Throws<ArgumentException>(() => new TariffPrices(perUnit, perMonth, "EUR", false, null));
        Assert.Throws<ArgumentException>(() => new TariffPrices(perUnit, perMonth, "EUR", false, 1m));
        Assert.Throws<ArgumentException>(() => new TariffPrices(perUnit, perMonth, "EUR", false, -0.1m));
        Assert.Throws<ArgumentException>(() => new TariffPrices(perUnit, perMonth, "EUR", false, 0.12345m));
        Assert.Throws<ArgumentException>(() => new TariffPrices(perUnit, perMonth, "eur", true, null));
        Assert.Throws<ArgumentNullException>(() => new TariffPrices(null!, perMonth, "EUR", true, null));
        Assert.Throws<ArgumentNullException>(() => new TariffPrices(perUnit, null!, "EUR", true, null));
        Assert.Equal(0m, new TariffPrices(perUnit, perMonth, "EUR", false, 0m).VatRate);
    }

    [Fact]
    public void Create_FromADocument_NeedsReview_ByHand_DoesNot()
    {
        var bill = Guid.CreateVersion7();
        var read = Tariff.Create(s_contract, Commodity.Gas, new DateOnly(2027, 1, 1), null, Unit.KilowattHour, s_gross, "  Bonus 50 € ", bill, s_at);
        var typed = Tariff.Create(s_contract, Commodity.Gas, new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31), Unit.KilowattHour, s_gross, " ", null, s_at);

        Assert.Equal((true, (Guid?)bill, "Bonus 50 €", 7), (read.NeedsReview, read.DocumentId, read.BonusNote, read.Id.Version));
        Assert.Equal((false, (string?)null), (typed.NeedsReview, typed.BonusNote));
        Assert.Equal(s_gross, read.Prices);
        Assert.Equal((s_contract, Unit.KilowattHour, "EUR", true), (read.ContractId, read.Unit, read.Currency, read.IncludesVat));
    }

    [Fact]
    public void Create_RejectsWhatDoesNotFit()
    {
        var from = new DateOnly(2027, 1, 1);

        Assert.Throws<ArgumentException>(() => Tariff.Create(Guid.Empty, Commodity.Gas, from, null, Unit.KilowattHour, s_gross, null, null, s_at));
        Assert.Throws<ArgumentException>(() => Tariff.Create(s_contract, Commodity.Gas, from, null, Unit.KilowattHour, s_gross, null, Guid.Empty, s_at));
        Assert.Throws<ArgumentException>(() => Tariff.Create(s_contract, Commodity.Water, from, null, Unit.KilowattHour, s_gross, null, null, s_at));
        Assert.Throws<ArgumentException>(() => Tariff.Create(s_contract, Commodity.Gas, from, from.AddDays(-1), Unit.KilowattHour, s_gross, null, null, s_at));
        Assert.Throws<ArgumentException>(() => Tariff.Create(
            s_contract, Commodity.Gas, from, null, Unit.KilowattHour, s_gross, new string('x', Tariff.MaxBonusNoteLength + 1), null, s_at));
        Assert.Throws<ArgumentNullException>(() => Tariff.Create(s_contract, Commodity.Gas, from, null, Unit.KilowattHour, null!, null, null, s_at));
    }

    [Fact]
    public void Validity_ChangeEndAndConfirm()
    {
        var tariff = Tariff.Create(s_contract, Commodity.Electricity, new DateOnly(2027, 1, 1), null, Unit.KilowattHour, s_gross, null, Guid.CreateVersion7(), s_at);
        Assert.Equal((false, true, true), (tariff.IsValidOn(new DateOnly(2026, 12, 31)), tariff.IsValidOn(new DateOnly(2027, 1, 1)), tariff.IsValidOn(new DateOnly(2099, 1, 1))));

        tariff.End(new DateOnly(2027, 6, 30), s_at.AddDays(1));
        Assert.Equal((false, true), (tariff.IsValidOn(new DateOnly(2027, 7, 1)), tariff.NeedsReview));
        Assert.Throws<ArgumentException>(() => tariff.End(new DateOnly(2026, 12, 31), s_at));

        tariff.Confirm(s_at.AddDays(2));
        Assert.Equal((false, s_at.AddDays(2)), (tariff.NeedsReview, tariff.ChangedAt));

        var net = Prices(0.25m, 10m, includesVat: false, vatRate: 0.07m);
        tariff.Change(new DateOnly(2027, 2, 1), null, net, "neu", s_at.AddDays(3));
        Assert.Equal((new DateOnly(2027, 2, 1), (DateOnly?)null, net, "neu"), (tariff.ValidFrom, tariff.ValidTo, tariff.Prices, tariff.BonusNote));
        Assert.Throws<ArgumentException>(() => tariff.Change(new DateOnly(2027, 2, 1), new DateOnly(2027, 1, 1), net, null, s_at));
    }

    private static TariffPrices Prices(decimal working, decimal basePrice, bool includesVat, decimal? vatRate, PriceBasis basis = PriceBasis.PerMonth) =>
        new(new PriceComponent(working, PriceBasis.PerUnit), new PriceComponent(basePrice, basis), "EUR", includesVat, vatRate);
}
