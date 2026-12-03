using NoMorePaper.Application.Check24;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Check24;

/// <summary>
/// The CHECK24 address from spike F0 (docs/kb/check24-spike.md), checked with fixed sample values against its
/// structure only: CI never calls CHECK24. ADR-0029: nothing but commodity, consumption and postcode goes into it.
/// </summary>
public sealed class Check24LinkBuilderTests
{
    private const string Fallback = "https://www.check24.de/strom-gas/energievergleich/";

    [Fact]
    public void Electricity_OpensTheFilledInComparison()
    {
        var link = Check24LinkBuilder.Build(new HandoffRequest(Commodity.Electricity, 2500m, Unit.KilowattHour, "80339"));

        Assert.Equal(HandoffOutcome.Prefilled, link.Outcome);
        Assert.Equal("https://energie.check24.de/ergebnis/strom/?totalconsumption=2500&zipcode=80339", link.Address!.OriginalString);
        Assert.Equal(2500, link.YearlyKilowattHours);
        Assert.Equal("80339", link.PostalCode);
        Assert.Null(link.ConversionFactor);
        Assert.False(link.IsApproximation);
        Assert.Null(link.Problem);
    }

    [Fact]
    public void GasInKilowattHours_IsTakenAsItIs()
    {
        var link = Check24LinkBuilder.Build(new HandoffRequest(Commodity.Gas, 15000m, Unit.KilowattHour, "80339"));

        Assert.Equal("https://energie.check24.de/ergebnis/gas/?totalconsumption=15000&zipcode=80339", link.Address!.OriginalString);
        Assert.Null(link.ConversionFactor);
        Assert.False(link.IsApproximation);
    }

    [Fact]
    public void GasInCubicMetres_WithoutFactor_UsesTenKilowattHoursAndSaysItIsAnApproximation()
    {
        var link = Check24LinkBuilder.Build(new HandoffRequest(Commodity.Gas, 1500m, Unit.CubicMetre, "80339"));

        Assert.Equal(HandoffOutcome.Prefilled, link.Outcome);
        Assert.Equal("https://energie.check24.de/ergebnis/gas/?totalconsumption=15000&zipcode=80339", link.Address!.OriginalString);
        Assert.Equal(15000, link.YearlyKilowattHours);
        Assert.Equal(Check24LinkBuilder.ApproximateKilowattHoursPerCubicMetre, link.ConversionFactor);
        Assert.True(link.IsApproximation);
    }

    [Fact]
    public void GasInCubicMetres_WithTheBillsFactor_IsConvertedWithItAndRounded()
    {
        var link = Check24LinkBuilder.Build(new HandoffRequest(Commodity.Gas, 1234m, Unit.CubicMetre, "80339", 11.2345m));

        // 1234 × 11.2345 = 13863.373 → 13863 kWh
        Assert.Equal("https://energie.check24.de/ergebnis/gas/?totalconsumption=13863&zipcode=80339", link.Address!.OriginalString);
        Assert.Equal(11.2345m, link.ConversionFactor);
        Assert.False(link.IsApproximation);
    }

    [Theory]
    [InlineData(2500.4, 2500)]
    [InlineData(2500.5, 2501)]
    [InlineData(0.5, 1)]
    public void Consumption_IsRoundedToWholeKilowattHours(double consumption, int expected)
    {
        var link = Check24LinkBuilder.Build(new HandoffRequest(Commodity.Electricity, (decimal)consumption, Unit.KilowattHour, "80339"));

        Assert.Equal(expected, link.YearlyKilowattHours);
        Assert.EndsWith($"?totalconsumption={expected}&zipcode=80339", link.Address!.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public void PostalCode_IsTrimmed()
    {
        var link = Check24LinkBuilder.Build(new HandoffRequest(Commodity.Electricity, 2500m, Unit.KilowattHour, " 01067 "));

        Assert.Equal("https://energie.check24.de/ergebnis/strom/?totalconsumption=2500&zipcode=01067", link.Address!.OriginalString);
    }

    [Theory]
    [InlineData(Commodity.Water, Unit.CubicMetre)]
    [InlineData(Commodity.DistrictHeating, Unit.MegawattHour)]
    [InlineData(Commodity.DistrictHeating, Unit.KilowattHour)]
    public void WaterAndDistrictHeating_HaveNoComparison(Commodity commodity, Unit unit)
    {
        var link = Check24LinkBuilder.Build(new HandoffRequest(commodity, 120m, unit, "80339"));

        Assert.Equal(HandoffOutcome.NoComparison, link.Outcome);
        Assert.Equal(commodity, link.Commodity);
        Assert.Null(link.Address);
        Assert.Null(link.YearlyKilowattHours);
        Assert.Null(link.PostalCode);
    }

    [Theory]
    [InlineData(null, "80339")]
    [InlineData(2500, null)]
    [InlineData(2500, "   ")]
    [InlineData(null, null)]
    public void MissingConsumptionOrPostalCode_OpensTheEmptyComparison(int? consumption, string? postalCode)
    {
        var link = Check24LinkBuilder.Build(new HandoffRequest(Commodity.Electricity, consumption, Unit.KilowattHour, postalCode));

        Assert.Equal(HandoffOutcome.Fallback, link.Outcome);
        Assert.Equal(Fallback, link.Address!.OriginalString);
        Assert.Equal(consumption, link.YearlyKilowattHours);
        Assert.Equal(string.IsNullOrWhiteSpace(postalCode) ? null : postalCode, link.PostalCode);
        Assert.Null(link.Problem);
    }

    [Fact]
    public void GasInCubicMetres_WithoutPostalCode_StillSaysHowItWasConverted()
    {
        var link = Check24LinkBuilder.Build(new HandoffRequest(Commodity.Gas, 1500m, Unit.CubicMetre, null));

        Assert.Equal(HandoffOutcome.Fallback, link.Outcome);
        Assert.Equal(15000, link.YearlyKilowattHours);
        Assert.True(link.IsApproximation);
    }

    [Theory]
    [InlineData("8033")]
    [InlineData("803390")]
    [InlineData("8033a")]
    [InlineData("80 39")]
    [InlineData("８０３３９")]
    public void APostalCodeThatIsNotFiveDigits_IsInvalid(string postalCode)
    {
        var link = Check24LinkBuilder.Build(new HandoffRequest(Commodity.Gas, 15000m, Unit.KilowattHour, postalCode));

        Assert.Equal(HandoffOutcome.Invalid, link.Outcome);
        Assert.Equal(HandoffProblem.PostalCode, link.Problem);
        Assert.Null(link.Address);
        Assert.Null(link.PostalCode);
    }

    [Fact]
    public void AnInvalidPostalCode_KeepsTheConvertedConsumption()
    {
        var link = Check24LinkBuilder.Build(new HandoffRequest(Commodity.Gas, 1500m, Unit.CubicMetre, "8033"));

        Assert.Equal(HandoffProblem.PostalCode, link.Problem);
        Assert.Null(link.Address);
        Assert.Equal(15000, link.YearlyKilowattHours);
        Assert.Equal(10m, link.ConversionFactor);
        Assert.True(link.IsApproximation);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(0.4)]
    [InlineData(1_000_000.5)]
    [InlineData(5_000_000)]
    public void AConsumptionNotAboveZeroOrBeyondAHousehold_IsInvalid(double consumption)
    {
        var link = Check24LinkBuilder.Build(new HandoffRequest(Commodity.Electricity, (decimal)consumption, Unit.KilowattHour, "80339"));

        AssertInvalid(link, HandoffProblem.Consumption);
    }

    [Fact]
    public void AnInvalidConsumption_IsReportedEvenWithoutPostalCode()
    {
        var link = Check24LinkBuilder.Build(new HandoffRequest(Commodity.Electricity, -5m, Unit.KilowattHour, null));

        AssertInvalid(link, HandoffProblem.Consumption);
    }

    [Fact]
    public void AHugeVolume_IsInvalid_WithoutOverflow()
    {
        var link = Check24LinkBuilder.Build(new HandoffRequest(Commodity.Gas, decimal.MaxValue, Unit.CubicMetre, "80339", 100m));

        AssertInvalid(link, HandoffProblem.Consumption);
    }

    [Theory]
    [InlineData(Commodity.Electricity, Unit.CubicMetre)]
    [InlineData(Commodity.Electricity, Unit.MegawattHour)]
    [InlineData(Commodity.Gas, Unit.MegawattHour)]
    [InlineData(Commodity.Gas, (Unit)99)]
    public void AUnitThatDoesNotFitTheCommodity_IsInvalid(Commodity commodity, Unit unit)
    {
        AssertInvalid(Check24LinkBuilder.Build(new HandoffRequest(commodity, 2500m, unit, "80339")), HandoffProblem.Unit);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    [InlineData(100.01)]
    public void AnImplausibleFactor_IsInvalid(double factor)
    {
        var link = Check24LinkBuilder.Build(new HandoffRequest(Commodity.Gas, 1500m, Unit.CubicMetre, "80339", (decimal)factor));

        AssertInvalid(link, HandoffProblem.ConversionFactor);
    }

    [Fact]
    public void AnUnknownCommodity_IsInvalid()
    {
        AssertInvalid(Check24LinkBuilder.Build(new HandoffRequest((Commodity)99, 2500m, Unit.KilowattHour, "80339")), HandoffProblem.Commodity);
    }

    [Fact]
    public void Build_RequiresARequest() => Assert.Throws<ArgumentNullException>(() => Check24LinkBuilder.Build(null!));

    private static void AssertInvalid(HandoffLink link, HandoffProblem problem)
    {
        Assert.Equal(HandoffOutcome.Invalid, link.Outcome);
        Assert.Equal(problem, link.Problem);
        Assert.Null(link.Address);
        Assert.Null(link.YearlyKilowattHours);
        Assert.Null(link.PostalCode);
    }
}
