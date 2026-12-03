using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Contracts.Costs;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Domain.Tests.Contracts;

public sealed class YearCostCalculatorTests
{
    private static readonly DateTimeOffset s_at = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly s_today = new(2026, 12, 3);
    private static readonly Guid s_owner = Guid.CreateVersion7();

    [Fact]
    public void Years_WithPricesAndReadings_AreComputedNotEstimated()
    {
        var contract = Active(new DateOnly(2026, 1, 1));
        var meter = Meter.Create(contract.Id, Commodity.Electricity, Unit.KilowattHour, null, null, s_at);
        var readings = new[] { Read(meter, new DateOnly(2025, 12, 31), 0m), Read(meter, new DateOnly(2026, 12, 31), 3650m) };

        var years = YearCostCalculator.Years(contract, meter, [PricedFrom(contract, new DateOnly(2026, 1, 1), null)], readings, s_today);

        // 3 650 kWh × 0.30 + 12 × 12 = 1 239 EUR.
        Assert.Equal([new ContractYearCost(2026, new Money(1239m, "EUR"), Estimated: false, Consumption: 3650m)], years);
    }

    [Fact]
    public void Years_WithoutCompleteData_FallBackToThePrepayment_ScaledToTheDaysRun()
    {
        var contract = Active(new DateOnly(2026, 7, 1));
        contract.SetCosts(new Money(100m, "EUR"), null, s_at);

        var years = YearCostCalculator.Years(contract, null, [], [], s_today);

        // 184 of 365 days × 12 × 100 EUR.
        Assert.Equal([new ContractYearCost(2026, new Money(604.93m, "EUR"), Estimated: true, Consumption: null)], years);
    }

    [Fact]
    public void Years_AGapInThePrices_FallsBackToTheEstimate()
    {
        var contract = Active(new DateOnly(2026, 1, 1));
        contract.SetCosts(new Money(100m, "EUR"), null, s_at);
        var meter = Meter.Create(contract.Id, Commodity.Electricity, Unit.KilowattHour, null, null, s_at);
        var readings = new[] { Read(meter, new DateOnly(2025, 12, 31), 0m), Read(meter, new DateOnly(2026, 12, 31), 3650m) };

        var years = YearCostCalculator.Years(contract, meter, [PricedFrom(contract, new DateOnly(2026, 3, 1), null)], readings, s_today);

        Assert.Equal([new ContractYearCost(2026, new Money(1200m, "EUR"), Estimated: true, Consumption: null)], years);
    }

    [Fact]
    public void Years_AnOverlappingNewerTariff_WinsFromItsFirstDay()
    {
        var contract = Active(new DateOnly(2026, 1, 1));
        var meter = Meter.Create(contract.Id, Commodity.Electricity, Unit.KilowattHour, null, null, s_at);
        var readings = new[] { Read(meter, new DateOnly(2025, 12, 31), 0m), Read(meter, new DateOnly(2026, 12, 31), 3650m) };
        var old = PricedFrom(contract, new DateOnly(2026, 1, 1), null);
        var newer = Tariff.Create(
            contract.Id, contract.Commodity, new DateOnly(2026, 7, 1), null, Unit.KilowattHour,
            new TariffPrices(new PriceComponent(0.60m, PriceBasis.PerUnit), new PriceComponent(0m, PriceBasis.PerMonth), "EUR", true, null), null, null, s_at);

        var years = YearCostCalculator.Years(contract, meter, [old, newer], readings, s_today);

        // 181 days (Jan-Jun) × 10 kWh × 0.30 + 6 × 12 base, then 184 days × 10 kWh × 0.60.
        var year = Assert.Single(years);
        Assert.False(year.Estimated);
        Assert.Equal(3650m, year.Consumption);
        Assert.True(year.Cost.Value > 1239m);
    }

    [Fact]
    public void Years_WithoutAnyFigure_ThereIsNoYear()
    {
        var contract = Active(new DateOnly(2026, 1, 1));

        Assert.Empty(YearCostCalculator.Years(contract, null, [], [], s_today));
    }

    [Fact]
    public void Years_OfASuggestion_AreEmpty()
    {
        var suggestion = UtilityContract.Suggest(s_owner, false, Commodity.Gas, "Gas AG", null, s_at);
        suggestion.SetTerm(new ContractTerm(new DateOnly(2026, 1, 1), 12, 12), null, s_at);
        suggestion.SetCosts(new Money(100m, "EUR"), null, s_at);

        Assert.Empty(YearCostCalculator.Years(suggestion, null, [], [], s_today));
    }

    [Fact]
    public void Years_OfAnEndedContract_StopAtItsLastDay()
    {
        var contract = Active(new DateOnly(2026, 1, 1));
        contract.SetCosts(new Money(100m, "EUR"), null, s_at);
        contract.End(new DateOnly(2026, 3, 31), s_at);

        var years = YearCostCalculator.Years(contract, null, [], [], new DateOnly(2028, 5, 1));

        // 90 of 365 days × 1 200 EUR.
        Assert.Equal([new ContractYearCost(2026, new Money(295.89m, "EUR"), Estimated: true, Consumption: null)], years);
    }

    [Fact]
    public void Years_ListAtMostTheNewestTen()
    {
        var contract = Active(new DateOnly(2010, 1, 1));
        contract.SetCosts(new Money(10m, "EUR"), null, s_at);

        var years = YearCostCalculator.Years(contract, null, [], [], s_today);

        Assert.Equal((YearCostCalculator.MaxYears, 2017, 2026), (years.Count, years[0].Year, years[^1].Year));
    }

    private static UtilityContract Active(DateOnly start)
    {
        var contract = UtilityContract.Create(s_owner, false, Commodity.Electricity, "Stadtwerke", null, s_at);
        contract.SetTerm(new ContractTerm(start, 12, 12), null, s_at);
        return contract;
    }

    private static Reading Read(Meter meter, DateOnly day, decimal value) =>
        Reading.Record(meter.Id, day, value, ReadingSource.Manual, null, s_at);

    private static Tariff PricedFrom(UtilityContract contract, DateOnly from, DateOnly? to) =>
        Tariff.Create(
            contract.Id, contract.Commodity, from, to, Unit.KilowattHour,
            new TariffPrices(new PriceComponent(0.30m, PriceBasis.PerUnit), new PriceComponent(12m, PriceBasis.PerMonth), "EUR", true, null),
            null, null, s_at);
}
