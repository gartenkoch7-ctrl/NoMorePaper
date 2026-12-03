using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Domain.Tests.Supply;

public sealed class UnitsTests
{
    [Theory]
    [InlineData(Commodity.Electricity, Unit.KilowattHour, true)]
    [InlineData(Commodity.Electricity, Unit.CubicMetre, false)]
    [InlineData(Commodity.Electricity, Unit.MegawattHour, false)]
    [InlineData(Commodity.Gas, Unit.CubicMetre, true)]
    [InlineData(Commodity.Gas, Unit.KilowattHour, true)]
    [InlineData(Commodity.Gas, Unit.MegawattHour, false)]
    [InlineData(Commodity.Water, Unit.CubicMetre, true)]
    [InlineData(Commodity.Water, Unit.KilowattHour, false)]
    [InlineData(Commodity.DistrictHeating, Unit.KilowattHour, true)]
    [InlineData(Commodity.DistrictHeating, Unit.MegawattHour, true)]
    [InlineData(Commodity.DistrictHeating, Unit.CubicMetre, false)]
    public void IsAllowed_FollowsTheCommodity(Commodity commodity, Unit unit, bool allowed) =>
        Assert.Equal(allowed, CommodityUnits.IsAllowed(commodity, unit));

    [Theory]
    [InlineData(Commodity.Electricity, Unit.KilowattHour)]
    [InlineData(Commodity.Gas, Unit.KilowattHour)]
    [InlineData(Commodity.Water, Unit.CubicMetre)]
    [InlineData(Commodity.DistrictHeating, Unit.KilowattHour)]
    public void PriceUnit_IsKilowattHoursForEnergy_AndCubicMetresForWater(Commodity commodity, Unit unit) =>
        Assert.Equal(unit, CommodityUnits.PriceUnit(commodity));

    [Fact]
    public void UnknownCommodities_AndUnits_AreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CommodityUnits.IsAllowed((Commodity)99, Unit.KilowattHour));
        Assert.Throws<ArgumentOutOfRangeException>(() => CommodityUnits.PriceUnit((Commodity)99));
        Assert.Throws<ArgumentException>(() => CommodityUnits.Require(Commodity.Gas, (Unit)99, "unit"));
        Assert.Throws<ArgumentException>(() => CommodityUnits.Require(Commodity.Water, Unit.KilowattHour, "unit"));
        CommodityUnits.Require(Commodity.Water, Unit.CubicMetre, "unit");
    }

    [Theory]
    [InlineData(Unit.KilowattHour, Unit.KilowattHour, "12.5", null, "12.5")]
    [InlineData(Unit.MegawattHour, Unit.KilowattHour, "1.25", null, "1250")]
    [InlineData(Unit.KilowattHour, Unit.MegawattHour, "1250", null, "1.25")]
    [InlineData(Unit.CubicMetre, Unit.KilowattHour, "100", "10.5", "1050")]
    [InlineData(Unit.KilowattHour, Unit.CubicMetre, "1050", "10.5", "100")]
    [InlineData(Unit.CubicMetre, Unit.MegawattHour, "100", "10", "1")]
    [InlineData(Unit.CubicMetre, Unit.CubicMetre, "3", null, "3")]
    public void Convert_ConvertsWithTheKnownFactors(Unit from, Unit to, string value, string? factor, string expected) =>
        Assert.Equal(Parse(expected), UnitConversion.Convert(Parse(value), from, to, factor is null ? null : Parse(factor)));

    [Theory]
    [InlineData(Unit.CubicMetre, Unit.KilowattHour)]
    [InlineData(Unit.KilowattHour, Unit.CubicMetre)]
    [InlineData((Unit)99, Unit.KilowattHour)]
    [InlineData(Unit.KilowattHour, (Unit)99)]
    public void Convert_WithoutAFactor_CannotConvertCubicMetres(Unit from, Unit to) =>
        Assert.Null(UnitConversion.Convert(1m, from, to));

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void Convert_RejectsAFactorThatIsNotPositive(string factor) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => UnitConversion.Convert(1m, Unit.CubicMetre, Unit.KilowattHour, Parse(factor)));

    private static decimal Parse(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
