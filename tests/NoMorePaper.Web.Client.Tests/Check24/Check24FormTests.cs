using System.Globalization;
using NoMorePaper.Contracts.Check24;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Check24;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Check24;

/// <summary>The values of the CHECK24 dialog: kWh in the field, a contract's m³ converted once by the server.</summary>
public sealed class Check24FormTests
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    [Fact]
    public void KilowattHours_AreShownInTheField_AndSentAsTyped()
    {
        var form = Check24Form.Start(CommodityDto.Electricity, 2500m, UnitDto.KilowattHour, null, " 80339 ", German);

        Assert.Equal("2.500", form.Consumption);
        Assert.Equal("80339", form.PostalCode);
        Assert.Equal(new PriceComparisonRequestDto(CommodityDto.Electricity, 2500m, UnitDto.KilowattHour, "80339", null), form.ToRequest(German));
    }

    [Fact]
    public void CubicMetres_AreSentInTheirUnit_UntilTheServerHasConvertedThem()
    {
        var form = Check24Form.Start(CommodityDto.Gas, 1500m, UnitDto.CubicMetre, null, "80339", German);

        Assert.Equal(string.Empty, form.Consumption);
        Assert.Equal(new PriceComparisonRequestDto(CommodityDto.Gas, 1500m, UnitDto.CubicMetre, "80339", null), form.ToRequest(German));

        var again = form.Apply(Link(15000, 10m, approximation: true), German);

        Assert.False(again);
        Assert.Equal("15.000", form.Consumption);
        Assert.Equal(10m, form.ConvertedWith);
        Assert.True(form.IsApproximation);
        Assert.Equal(new PriceComparisonRequestDto(CommodityDto.Gas, 15000m, UnitDto.KilowattHour, "80339", null), form.ToRequest(German));
    }

    [Fact]
    public void AnInvalidPostalCode_StillFillsTheConvertedConsumption()
    {
        var form = Check24Form.Start(CommodityDto.Gas, 1500m, UnitDto.CubicMetre, null, "8033", German);
        var invalid = new PriceComparisonLinkDto(
            PriceComparisonOutcomeDto.Invalid, CommodityDto.Gas, null, 15000, null, 10m, true, PriceComparisonProblemDto.PostalCode);

        Assert.False(form.Apply(invalid, German));
        Assert.Equal("15.000", form.Consumption);
        Assert.True(form.IsApproximation);
    }

    [Fact]
    public void TheBillsFactor_IsSentWithTheCubicMetres()
    {
        var form = Check24Form.Start(CommodityDto.Gas, 1500m, UnitDto.CubicMetre, 11.2m, null, German);

        Assert.Equal(new PriceComparisonRequestDto(CommodityDto.Gas, 1500m, UnitDto.CubicMetre, null, 11.2m), form.ToRequest(German));
    }

    [Fact]
    public void TypingIntoTheField_EndsTheConversionNote()
    {
        var form = Check24Form.Start(CommodityDto.Gas, 1500m, UnitDto.CubicMetre, null, "80339", German);
        form.Apply(Link(15000, 10m, approximation: true), German);

        form.ChangeConsumption("16.000");

        Assert.Null(form.ConvertedWith);
        Assert.False(form.IsApproximation);
        Assert.Equal(16000m, form.ToRequest(German)!.YearlyConsumption);
    }

    [Fact]
    public void AValueTheServerCouldNotConvert_LeavesTheFieldEmpty_AndAsksAgain()
    {
        var form = Check24Form.Start(CommodityDto.Water, 120m, UnitDto.CubicMetre, null, "80339", German);
        var noComparison = new PriceComparisonLinkDto(PriceComparisonOutcomeDto.NoComparison, CommodityDto.Water, null, null, null, null, false, null);

        Assert.True(form.Apply(noComparison, German));
        Assert.Equal(string.Empty, form.Consumption);
        Assert.Equal(new PriceComparisonRequestDto(CommodityDto.Water, null, UnitDto.KilowattHour, "80339", null), form.ToRequest(German));
        Assert.False(form.Apply(noComparison, German));
    }

    [Fact]
    public void AnAnswerAfterTheConversion_ChangesNothing()
    {
        var form = Check24Form.Start(CommodityDto.Electricity, 2500m, UnitDto.KilowattHour, null, "80339", German);

        Assert.False(form.Apply(Link(9999, null, approximation: false), German));
        Assert.Equal("2.500", form.Consumption);
        Assert.Null(form.ConvertedWith);
    }

    [Fact]
    public void AnEmptyField_IsSentAsUnknown()
    {
        var form = Check24Form.Start(CommodityDto.Electricity, null, UnitDto.KilowattHour, null, null, German);

        form.ChangeConsumption("  ");

        Assert.Equal(new PriceComparisonRequestDto(CommodityDto.Electricity, null, UnitDto.KilowattHour, null, null), form.ToRequest(German));
        Assert.False(form.ConsumptionUnreadable);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("12 kWh")]
    public void TextThatIsNoNumber_IsNotSent(string text)
    {
        var form = Check24Form.Start(CommodityDto.Electricity, 2500m, UnitDto.KilowattHour, null, "80339", German);

        form.ChangeConsumption(text);

        Assert.Null(form.ToRequest(German));
        Assert.True(form.ConsumptionUnreadable);

        form.ChangeConsumption("2500");
        Assert.False(form.ConsumptionUnreadable);
        Assert.NotNull(form.ToRequest(German));
    }

    [Fact]
    public void Numbers_AreReadInTheShownCulture()
    {
        var form = Check24Form.Start(CommodityDto.Electricity, null, UnitDto.KilowattHour, null, "80339", CultureInfo.GetCultureInfo("en-GB"));

        form.ChangeConsumption("2,500.5");

        Assert.Equal(2500.5m, form.ToRequest(CultureInfo.GetCultureInfo("en-GB"))!.YearlyConsumption);
    }

    private static PriceComparisonLinkDto Link(int kilowattHours, decimal? factor, bool approximation) => new(
        PriceComparisonOutcomeDto.Prefilled, CommodityDto.Gas, new Uri("https://energie.check24.de/ergebnis/gas/?totalconsumption=1&zipcode=80339"),
        kilowattHours, "80339", factor, approximation, null);
}
