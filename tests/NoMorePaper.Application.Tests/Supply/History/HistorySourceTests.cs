using NoMorePaper.Application.Supply.History;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Supply.History;

public sealed class HistorySourceTests
{
    private static readonly BillingPeriod s_june = new(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30));

    [Fact]
    public void AFullMonth_HasConsumptionCostAndTheEffectivePrice()
    {
        // 10 kWh a day at 0.30 €/kWh plus 0.50 € a day: 300 kWh, 90 € + 15 € = 105 €, 0.35 €/kWh.
        var data = new HistoryData().Tariff(new DateOnly(2026, 1, 1), null, 0.30m, 0.50m)
            .Reading(new DateOnly(2026, 5, 31), 1000m).Reading(new DateOnly(2026, 6, 30), 1300m);

        var figures = new HistorySource(data.Bundle).Figures(s_june);

        Assert.Equal(300m, figures.Consumption);
        Assert.Equal(0.30m, figures.WorkingPrice);
        Assert.Equal(15.208333m, figures.BasePricePerMonth);
        Assert.Equal(0.35m, figures.EffectivePrice);
        Assert.Equal(new Money(105m, "EUR"), figures.Cost);
        Assert.False(figures.NeedsReview);
    }

    [Fact]
    public void AMonthNotCoveredByMeterValues_HasPricesOnly()
    {
        var data = new HistoryData().Tariff(new DateOnly(2026, 1, 1), null, 0.30m, 0.50m)
            .Reading(new DateOnly(2026, 5, 31), 1000m).Reading(new DateOnly(2026, 6, 15), 1150m);

        var figures = new HistorySource(data.Bundle).Figures(s_june);

        Assert.Null(figures.Consumption);
        Assert.Null(figures.EffectivePrice);
        Assert.Null(figures.Cost);
        Assert.Equal(0.30m, figures.WorkingPrice);
    }

    [Fact]
    public void APriceChangeInTheMonth_ShowsTheNewPrice_AndCostsEachPartWithItsOwnPrice()
    {
        var data = new HistoryData()
            .Tariff(new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 15), 0.30m)
            .Tariff(new DateOnly(2026, 6, 16), null, 0.40m)
            .Reading(new DateOnly(2026, 5, 31), 1000m).Reading(new DateOnly(2026, 6, 30), 1300m);

        var figures = new HistorySource(data.Bundle).Figures(s_june);

        // 150 kWh × 0.30 + 150 kWh × 0.40 = 105 €.
        Assert.Equal(0.40m, figures.WorkingPrice);
        Assert.Equal(new Money(105m, "EUR"), figures.Cost);
        Assert.Equal(0.35m, figures.EffectivePrice);
    }

    [Fact]
    public void ADayWithoutTariff_LeavesCostAndEffectivePriceOpen()
    {
        var data = new HistoryData().Tariff(new DateOnly(2026, 6, 10), null, 0.30m)
            .Reading(new DateOnly(2026, 5, 31), 1000m).Reading(new DateOnly(2026, 6, 30), 1300m);

        var figures = new HistorySource(data.Bundle).Figures(s_june);

        Assert.Equal(300m, figures.Consumption);
        Assert.Equal(0.30m, figures.WorkingPrice);
        Assert.Null(figures.Cost);
        Assert.Null(figures.EffectivePrice);
    }

    [Fact]
    public void NetPrices_AreShownGross()
    {
        var prices = new TariffPrices(
            new PriceComponent(0.25m, PriceBasis.PerUnit), new PriceComponent(120m, PriceBasis.PerYear), "EUR", false, 0.19m);
        var data = new HistoryData().Tariff(new DateOnly(2026, 1, 1), prices);

        var figures = new HistorySource(data.Bundle).Figures(s_june);

        Assert.Equal(0.2975m, figures.WorkingPrice);
        Assert.Equal(11.90m, figures.BasePricePerMonth);
    }

    [Fact]
    public void APricePerMegawattHour_IsShownPerKilowattHour()
    {
        var data = new HistoryData(Commodity.DistrictHeating).Tariff(new DateOnly(2026, 1, 1), null, 120m, unit: Unit.MegawattHour);

        var source = new HistorySource(data.Bundle);

        Assert.Equal(Unit.KilowattHour, source.PriceUnit);
        Assert.Equal(0.12m, source.Figures(s_june).WorkingPrice);
        Assert.Equal([new TariffPrice(new DateOnly(2026, 1, 1), 0.12m)], source.PricesByTariff());
    }

    [Fact]
    public void Gas_CountsCubicMetres_AndPricesPerKilowattHour()
    {
        // 1 m³ a day at 10 kWh/m³ and 0.10 €/kWh: 30 m³, 300 kWh, 30 €.
        var data = new HistoryData(Commodity.Gas, Unit.CubicMetre, 10m).Tariff(new DateOnly(2026, 1, 1), null, 0.10m)
            .Reading(new DateOnly(2026, 5, 31), 500m).Reading(new DateOnly(2026, 6, 30), 530m);

        var source = new HistorySource(data.Bundle);
        var figures = source.Figures(s_june);

        Assert.Equal(Unit.CubicMetre, source.ConsumptionUnit);
        Assert.Equal(Unit.KilowattHour, source.PriceUnit);
        Assert.Equal(30m, figures.Consumption);
        Assert.Equal(new Money(30m, "EUR"), figures.Cost);
        Assert.Equal(0.10m, figures.EffectivePrice);
    }

    [Fact]
    public void OverlappingTariffs_TheOneThatBeganLastApplies()
    {
        var data = new HistoryData().Tariff(new DateOnly(2026, 1, 1), null, 0.30m).Tariff(new DateOnly(2026, 6, 10), null, 0.40m);

        var source = new HistorySource(data.Bundle);

        Assert.Equal(0.40m, source.Figures(s_june).WorkingPrice);
        Assert.Equal(0.30m, source.Figures(new BillingPeriod(new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 31))).WorkingPrice);
    }

    [Theory]
    [InlineData(Commodity.Gas, Unit.CubicMetre, 10.0, 1.20, 0.12)]
    [InlineData(Commodity.DistrictHeating, Unit.MegawattHour, null, 120.0, 0.12)]
    [InlineData(Commodity.Electricity, Unit.KilowattHour, null, 0.30, 0.30)]
    [InlineData(Commodity.Water, Unit.CubicMetre, null, 2.15, 2.15)]
    public void TheTargetPrice_PerTheMetersUnit_IsComparedPerThePriceUnit(
        Commodity commodity, Unit meterUnit, double? factor, decimal target, decimal expected)
    {
        var data = new HistoryData(commodity, meterUnit, (decimal?)factor);

        Assert.Equal(expected, new HistorySource(data.Bundle).TargetPerPriceUnit(target));
    }

    [Fact]
    public void ATargetPerCubicMetreOfGas_WithoutFactor_CannotBeCompared()
    {
        var data = new HistoryData(Commodity.Gas, Unit.CubicMetre);

        var source = new HistorySource(data.Bundle);

        Assert.Null(source.TargetPerPriceUnit(1.20m));
        Assert.Null(source.TargetPerPriceUnit(null));
    }

    [Fact]
    public void ATariffFromADocument_IsToBeChecked()
    {
        var data = new HistoryData().Tariff(new DateOnly(2026, 1, 1), null, 0.30m, fromDocument: true);

        Assert.True(new HistorySource(data.Bundle).Figures(s_june).NeedsReview);
    }

    [Fact]
    public void AMeterValueFromABill_AroundTheMonth_IsToBeChecked()
    {
        var data = new HistoryData().Tariff(new DateOnly(2026, 1, 1), null, 0.30m)
            .Reading(new DateOnly(2026, 5, 31), 1000m).Reading(new DateOnly(2026, 7, 31), 1600m, fromBill: true);

        var source = new HistorySource(data.Bundle);

        Assert.True(source.Figures(s_june).NeedsReview);
        Assert.False(source.Figures(new BillingPeriod(new DateOnly(2026, 4, 1), new DateOnly(2026, 4, 30))).NeedsReview);
    }

    [Fact]
    public void TariffsInAnotherCurrencyThanTheNewest_AreLeftOut()
    {
        var data = new HistoryData()
            .Tariff(new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), 0.50m, currency: "CHF")
            .Tariff(new DateOnly(2026, 1, 1), null, 0.30m);

        var source = new HistorySource(data.Bundle);

        Assert.Equal("EUR", source.Currency);
        Assert.Equal([new TariffPrice(new DateOnly(2026, 1, 1), 0.30m)], source.PricesByTariff());
        Assert.Equal(new DateOnly(2026, 1, 1), source.FirstDay);
    }

    [Fact]
    public void WithoutAnything_TheCurrencyIsEuro_AndThereIsNoFirstDay()
    {
        var source = new HistorySource(new HistoryData(withMeter: false).Bundle);

        Assert.Equal(HistorySource.DefaultCurrency, source.Currency);
        Assert.Null(source.FirstDay);
        Assert.Equal(Unit.KilowattHour, source.ConsumptionUnit);
        Assert.Null(source.Figures(s_june).Consumption);
    }
}
