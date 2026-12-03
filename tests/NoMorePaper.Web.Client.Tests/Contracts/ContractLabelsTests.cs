using System.Globalization;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Contracts;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Contracts;

public sealed class ContractLabelsTests
{
    private static readonly CultureInfo s_de = CultureInfo.GetCultureInfo("de-DE");
    private static readonly CultureInfo s_en = CultureInfo.GetCultureInfo("en-US");

    private static TariffDto Tariff(UnitDto unit, decimal working, decimal basePrice, PriceBasisDto basis = PriceBasisDto.PerMonth) =>
        new(
            Guid.CreateVersion7(), new DateOnly(2026, 1, 1), null, unit, new PriceComponentDto(working, PriceBasisDto.PerUnit),
            new PriceComponentDto(basePrice, basis), "EUR", true, null, null, false, null);

    [Fact]
    public void WorkingPrice_OfElectricity_IsInCentsPerKilowattHour()
    {
        Assert.Equal("31,2 ct/kWh", ContractLabels.WorkingPrice(Tariff(UnitDto.KilowattHour, 0.312m, 14.5m), s_de));
        Assert.Equal("2,15 €/m³", ContractLabels.WorkingPrice(Tariff(UnitDto.CubicMetre, 2.15m, 14.5m), s_de));
    }

    [Fact]
    public void BasePrice_NamesItsPeriod() =>
        Assert.Equal("14,50 €/Monat", ContractLabels.BasePrice(Tariff(UnitDto.KilowattHour, 0.3m, 14.5m), "Monat", s_de));

    [Fact]
    public void Amount_FollowsTheLanguage()
    {
        Assert.Equal("2.184,60 €", ContractLabels.Amount(2184.6m, "EUR", s_de));
        Assert.Equal("2,184.60 €", ContractLabels.Amount(2184.6m, "EUR", s_en));
        Assert.Equal("5,00 CHF", ContractLabels.Amount(5m, "CHF", s_de));
    }

    [Fact]
    public void Keys_FollowTheEnums()
    {
        Assert.Equal("CtCommodityDistrictHeating", ContractLabels.CommodityKey(CommodityDto.DistrictHeating));
        Assert.Equal("CtStateEnded", ContractLabels.StateKey(ContractStateDto.Ended));
        Assert.Equal("CtBasisPerYear", ContractLabels.BasisKey(PriceBasisDto.PerYear));
        Assert.Equal(("CtMonthsOne", "CtMonths"), (ContractLabels.MonthsKey(1), ContractLabels.MonthsKey(12)));
        Assert.Equal("CtNoticeWeeksOne", ContractLabels.NoticeKey(new NoticePeriodDto(1, NoticeUnitDto.Weeks)));
        Assert.Equal("CtNoticeMonths", ContractLabels.NoticeKey(new NoticePeriodDto(3, NoticeUnitDto.Months)));
    }

    [Fact]
    public void EveryCommodityAndState_HasASymbol()
    {
        Assert.All(Enum.GetValues<CommodityDto>(), commodity => Assert.NotEmpty(ContractLabels.CommoditySymbol(commodity)));
        Assert.All(Enum.GetValues<ContractStateDto>(), state => Assert.NotEmpty(ContractLabels.StateSymbol(state)));
    }

    [Fact]
    public void Consumption_ShowsTheUnit() =>
        Assert.Equal("2.500 kWh", ContractLabels.Consumption(2500m, UnitDto.KilowattHour, s_de));
}
