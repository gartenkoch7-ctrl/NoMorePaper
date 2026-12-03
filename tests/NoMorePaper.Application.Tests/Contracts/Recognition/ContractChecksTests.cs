using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Contracts.Recognition;

public sealed class ContractChecksTests
{
    [Fact]
    public void Apply_KeepsEverythingTheBillBacks()
    {
        var (reading, rejected) = ContractChecks.Apply(ContractSamples.BillReading, ContractSamples.Bill);

        Assert.Empty(rejected);
        Assert.Equal(ContractSamples.BillReading with { MeterValues = reading.MeterValues }, reading);
        Assert.Equal(ContractSamples.BillReading.MeterValues, reading.MeterValues);
    }

    [Fact]
    public void Apply_KeepsEverythingThePriceLetterBacks()
    {
        var (reading, rejected) = ContractChecks.Apply(ContractSamples.LetterReading, ContractSamples.PriceLetter);

        Assert.Empty(rejected);
        Assert.Equal(ContractSamples.LetterReading with { MeterValues = reading.MeterValues }, reading);
    }

    [Fact]
    public void Apply_DropsNamesAndNumbersTheTextDoesNotHave()
    {
        var read = ContractSamples.BillReading with { Provider = "Energie Anderswo", ContractNumber = "VN 9999 0000", MeterNumber = "12" };

        var (reading, rejected) = ContractChecks.Apply(read, ContractSamples.Bill);

        Assert.Equal((null, null, null), (reading.Provider, reading.ContractNumber, reading.MeterNumber));
        Assert.Equal([ContractChecks.Provider, ContractChecks.ContractNumber, ContractChecks.MeterNumber], rejected);
    }

    [Fact]
    public void Apply_FindsNumbersWithOtherSpacing()
    {
        var (reading, _) = ContractChecks.Apply(ContractSamples.BillReading with { ContractNumber = "VN47110815" }, ContractSamples.Bill);

        Assert.Equal("VN47110815", reading.ContractNumber);
    }

    [Fact]
    public void Apply_DropsAPeriodWithADayNotInTheText_OrBackwards()
    {
        var missing = ContractChecks.Apply(ContractSamples.BillReading with { PeriodEnd = new DateOnly(2026, 10, 30) }, ContractSamples.Bill);
        var backwards = ContractChecks.Apply(
            ContractSamples.BillReading with { PeriodStart = ContractSamples.PeriodEnd, PeriodEnd = ContractSamples.PeriodStart }, ContractSamples.Bill);

        Assert.Equal((null, null), (missing.Checked.PeriodStart, missing.Checked.PeriodEnd));
        Assert.Equal((null, null), (backwards.Checked.PeriodStart, backwards.Checked.PeriodEnd));
        Assert.Equal([ContractChecks.Period], missing.Rejected);
    }

    [Fact]
    public void Apply_DropsAConsumptionNotInTheText_OrInAUnitTheCommodityDoesNotUse()
    {
        var other = ContractChecks.Apply(ContractSamples.BillReading with { Consumption = 3251m }, ContractSamples.Bill);
        var unit = ContractChecks.Apply(ContractSamples.BillReading with { ConsumptionUnit = Unit.CubicMetre }, ContractSamples.Bill);

        Assert.Equal((null, null), (other.Checked.Consumption, other.Checked.ConsumptionUnit));
        Assert.Null(unit.Checked.Consumption);
        Assert.Equal([ContractChecks.Consumption], other.Rejected);
    }

    [Fact]
    public void Apply_KeepsMeterValuesWithTheirDay_AtMostFour_OnePerDay()
    {
        var day = ContractSamples.PeriodStart;
        var values = new List<MeterValue>
        {
            new(day, 12345m, Unit.KilowattHour),
            new(day, 15595m, Unit.KilowattHour),
            new(ContractSamples.PeriodEnd, 15595m, Unit.KilowattHour),
            new(new DateOnly(2026, 1, 15), 15595m, null),
            new(ContractSamples.PeriodEnd, 3250.5m, null),
        };

        var (reading, rejected) = ContractChecks.Apply(ContractSamples.BillReading with { MeterValues = values }, ContractSamples.Bill);

        Assert.Equal([values[0], values[2]], reading.MeterValues);
        Assert.Equal([ContractChecks.MeterValueField], rejected);
    }

    [Theory]
    [InlineData("31.20", true, true)]
    [InlineData("31.20", false, false)]
    [InlineData("12.50", true, true)]
    public void Apply_DropsImplausibleWorkingPrices(string amount, bool inCents, bool kept)
    {
        var price = new PrintedPrice(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), inCents, PriceBasis.PerUnit);

        var (reading, rejected) = ContractChecks.Apply(ContractSamples.BillReading with { WorkingPrice = price }, ContractSamples.Bill);

        // 31,20 EUR per kWh is no price; 12,50 ct per kWh would be one, the check only asks the text and the range.
        Assert.Equal(!kept ? null : price, reading.WorkingPrice);
        Assert.Equal(kept ? Array.Empty<string>() : [ContractChecks.WorkingPrice], rejected);
    }

    [Fact]
    public void Apply_KeepsAPrice_ThatTheModelWroteInTheOtherMoneyUnit()
    {
        var inCents = new PrintedPrice(34.5m, InCents: true, PriceBasis.PerUnit);
        var inEuros = new PrintedPrice(0.125m, InCents: false, PriceBasis.PerMonth);
        var read = ContractSamples.BillReading with { WorkingPrice = inCents, BasePrice = inEuros };

        var (reading, rejected) = ContractChecks.Apply(read, "Strom: unit rate 0.3450 EUR/kWh, Grundpreis 12,5 ct/Monat");

        Assert.Equal((inCents, inEuros), (reading.WorkingPrice, reading.BasePrice));
        Assert.DoesNotContain(ContractChecks.WorkingPrice, rejected);
        Assert.DoesNotContain(ContractChecks.BasePrice, rejected);
    }

    [Fact]
    public void Apply_DropsABasePricePerUnit_AndOneTooHighPerYear()
    {
        var perUnit = ContractChecks.Apply(
            ContractSamples.BillReading with { BasePrice = new PrintedPrice(12.50m, false, PriceBasis.PerUnit) }, ContractSamples.Bill);
        var tooHigh = ContractChecks.Apply(
            ContractSamples.BillReading with { BasePrice = new PrintedPrice(3250m, false, PriceBasis.PerMonth) }, ContractSamples.Bill);

        Assert.Null(perUnit.Checked.BasePrice);
        Assert.Null(tooHigh.Checked.BasePrice);
        Assert.Equal([ContractChecks.BasePrice], tooHigh.Rejected);
    }

    [Fact]
    public void Apply_DropsDaysAndVatTheLetterDoesNotHave()
    {
        var read = ContractSamples.LetterReading with { PricesFrom = new DateOnly(2027, 2, 1), CancelBy = new DateOnly(2026, 12, 30), VatPercent = 7m };

        var (reading, rejected) = ContractChecks.Apply(read, ContractSamples.PriceLetter);

        Assert.Equal((null, null, null), (reading.PricesFrom, reading.CancelBy, reading.VatPercent));
        Assert.Equal([ContractChecks.Vat, ContractChecks.PricesFrom, ContractChecks.CancelBy], rejected);
    }

    [Theory]
    [InlineData(PriceBasis.PerDay, 365)]
    [InlineData(PriceBasis.PerMonth, 12)]
    [InlineData(PriceBasis.PerYear, 1)]
    public void PerYear_ScalesTheBasePrice(PriceBasis basis, int factor) => Assert.Equal(2m * factor, ContractChecks.PerYear(2m, basis));

    [Fact]
    public void PerYear_RefusesAPriceInEuroPerUnit() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ContractChecks.PerYear(1m, PriceBasis.PerUnit));

    [Fact]
    public void CompactNumber_KeepsLettersAndDigits_InUpperCase() => Assert.Equal("VN47110815", ContractChecks.CompactNumber("vn 4711-0815"));
}
