using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Domain.Tests.Supply;

public sealed class MeterTests
{
    private static readonly DateTimeOffset s_at = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid s_contract = Guid.CreateVersion7();

    [Fact]
    public void Create_KeepsUnit_TrimmedNumber_AndFactorOfAGasMeter()
    {
        var meter = Meter.Create(s_contract, Commodity.Gas, Unit.CubicMetre, "  1ESY1160123456 ", 10.234m, s_at);

        Assert.Equal((s_contract, Unit.CubicMetre, "1ESY1160123456", (decimal?)10.234m), (meter.ContractId, meter.Unit, meter.Number, meter.KilowattHoursPerCubicMetre));
        Assert.Equal(7, meter.Id.Version);
        Assert.Equal(1023.4m, meter.ConsumptionIn(100m, Unit.KilowattHour));
    }

    [Fact]
    public void Create_WithoutNumber_KeepsNone() =>
        Assert.Null(Meter.Create(s_contract, Commodity.Electricity, Unit.KilowattHour, "   ", null, s_at).Number);

    [Fact]
    public void Create_RejectsWhatDoesNotFit()
    {
        Assert.Throws<ArgumentException>(() => Meter.Create(Guid.Empty, Commodity.Electricity, Unit.KilowattHour, null, null, s_at));
        Assert.Throws<ArgumentException>(() => Meter.Create(s_contract, Commodity.Electricity, Unit.CubicMetre, null, null, s_at));
        Assert.Throws<ArgumentException>(() => Meter.Create(s_contract, Commodity.Water, Unit.CubicMetre, null, 10m, s_at));
        Assert.Throws<ArgumentException>(() => Meter.Create(s_contract, Commodity.Gas, Unit.KilowattHour, null, 10m, s_at));
        Assert.Throws<ArgumentException>(() => Meter.Create(s_contract, Commodity.Gas, Unit.CubicMetre, new string('1', Meter.MaxNumberLength + 1), null, s_at));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("20.001")]
    [InlineData("10.1234567")]
    public void Change_RejectsAFactorOutOfRange(string factor)
    {
        var meter = Meter.Create(s_contract, Commodity.Gas, Unit.CubicMetre, null, null, s_at);

        Assert.Throws<ArgumentException>(() => meter.Change(null, decimal.Parse(factor, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void Change_SetsNumberAndFactor_AndWaterCannotBeConvertedToKilowattHours()
    {
        var gas = Meter.Create(s_contract, Commodity.Gas, Unit.CubicMetre, null, null, s_at);
        var water = Meter.Create(s_contract, Commodity.Water, Unit.CubicMetre, "W-1", null, s_at);

        gas.Change("G-7", Meter.MaxKilowattHoursPerCubicMetre);

        Assert.Equal(("G-7", (decimal?)20m), (gas.Number, gas.KilowattHoursPerCubicMetre));
        Assert.Null(water.ConsumptionIn(5m, Unit.KilowattHour));
        Assert.Equal(5m, water.ConsumptionIn(5m, Unit.CubicMetre));
        Assert.Throws<ArgumentException>(() => water.Change("W-1", 10m));
        Assert.Equal(Commodity.Water, water.Commodity);
    }
}
