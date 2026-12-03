using System.Globalization;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Supply.History;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Supply.History;

public sealed class HistoryFormatTests
{
    private static readonly CultureInfo s_de = CultureInfo.GetCultureInfo("de-DE");
    private static readonly CultureInfo s_en = CultureInfo.GetCultureInfo("en");

    [Fact]
    public void EuroPricesPerKilowattHour_AreWrittenInCents()
    {
        var format = new HistoryFormat(HistorySample.Electricity(), s_de);

        Assert.Equal("ct/kWh", format.PriceUnit);
        Assert.Equal("31,2", format.Price(0.312m));
        Assert.Equal("27,85", format.Price(0.2785m));
        Assert.Equal("30,0", format.Price(0.30m));
        Assert.Equal("31.2", new HistoryFormat(HistorySample.Electricity(), s_en).Price(0.312m));
    }

    [Fact]
    public void WaterPrices_AreWrittenInEurosPerCubicMetre()
    {
        var water = HistorySample.Electricity() with { Commodity = CommodityDto.Water, ConsumptionUnit = UnitDto.CubicMetre, PriceUnit = UnitDto.CubicMetre };
        var format = new HistoryFormat(water, s_de);

        Assert.False(format.CentPrices);
        Assert.Equal("€/m³", format.PriceUnit);
        Assert.Equal("m³", format.ConsumptionUnit);
        Assert.Equal("2,15", format.Price(2.15m));
        Assert.Equal("2,1534", format.Price(2.1534m));
    }

    [Fact]
    public void AnotherCurrency_IsWrittenByItsCode()
    {
        var format = new HistoryFormat(HistorySample.Electricity() with { Currency = "CHF" }, s_de);

        Assert.Equal("CHF/kWh", format.PriceUnit);
        Assert.Equal("0,312", format.Price(0.312m));
    }

    [Theory]
    [InlineData(0.12, "de-DE", "+12 %")]
    [InlineData(-0.015, "de-DE", "-1,5 %")]
    [InlineData(0.0004, "de-DE", "0 %")]
    [InlineData(0.0791, "de-DE", "+7,9 %")]
    [InlineData(0.12, "en", "+12%")]
    public void AChange_IsRoundedToATenthOfAPercent(decimal fraction, string culture, string expected) =>
        Assert.Equal(expected, new HistoryFormat(HistorySample.Electricity(), CultureInfo.GetCultureInfo(culture)).Change(fraction));

    [Fact]
    public void TheSizeOfAChange_HasNoSign() =>
        Assert.Equal("5 %", new HistoryFormat(HistorySample.Electricity(), s_de).ChangeSize(-0.05m));

    [Fact]
    public void ConsumptionAndMoney_HaveTheirOwnDigits()
    {
        var format = new HistoryFormat(HistorySample.Electricity(), s_de);

        Assert.Equal("2.500", format.Consumption(2500m));
        Assert.Equal("12,5", format.Consumption(12.5m));
        Assert.Equal("12,90", format.Money(12.9m));
        Assert.Equal("2.500", format.Figure(HistoryViewDto.Consumption, 2500m));
        Assert.Equal("kWh", format.UnitOf(HistoryViewDto.Consumption));
        Assert.Equal("ct/kWh", format.UnitOf(HistoryViewDto.EffectivePrice));
    }

    [Fact]
    public void APeriod_IsAMonthOrAYear()
    {
        var month = new HistoryFormat(HistorySample.Electricity(), s_de);
        var year = new HistoryFormat(HistorySample.Electricity() with { Step = HistoryStepDto.Year }, s_de);

        Assert.Equal("Januar 2025", month.Period(new DateOnly(2025, 1, 1)));
        Assert.Equal("Jan 25", month.AxisLabel(new DateOnly(2025, 1, 1)));
        Assert.Equal("2025", year.Period(new DateOnly(2025, 1, 1)));
        Assert.Equal("2025", year.AxisLabel(new DateOnly(2025, 1, 1)));
        Assert.Equal("January 2025", new HistoryFormat(HistorySample.Electricity(), s_en).Period(new DateOnly(2025, 1, 1)));
    }
}
