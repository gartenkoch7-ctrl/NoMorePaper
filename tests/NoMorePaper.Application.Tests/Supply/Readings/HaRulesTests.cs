using NoMorePaper.Application.Supply.Readings.HomeAssistant;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Supply.Readings;

public sealed class HaRulesTests
{
    [Theory]
    [InlineData("http://homeassistant.local:8123", "http://homeassistant.local:8123")]
    [InlineData("  https://ha.example.test/ ", "https://ha.example.test")]
    [InlineData("http://192.168.1.5:8123/ha/", "http://192.168.1.5:8123/ha")]
    [InlineData("homeassistant.local", null)]
    [InlineData("ftp://ha.local", null)]
    [InlineData("file:///etc/hosts", null)]
    [InlineData("gopher://ha.local:70", null)]
    [InlineData("http://", null)]
    [InlineData("http://user:pw@ha.local", null)]
    [InlineData("http://ha.local/?x=1", null)]
    [InlineData("http://ha.local/#a", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void CleanAddress_AcceptsOnlyPlainHttpAddresses(string? address, string? expected) =>
        Assert.Equal(expected, HaRules.CleanAddress(address));

    [Theory]
    [InlineData("abc.DEF-123_x", "abc.DEF-123_x")]
    [InlineData("  tok  ", "tok")]
    [InlineData("with blank", null)]
    [InlineData("tab\tinside", null)]
    [InlineData("", null)]
    public void CleanToken_RejectsBlanksInside(string token, string? expected) =>
        Assert.Equal(expected, HaRules.CleanToken(token));

    [Theory]
    [InlineData("sensor.power_meter", true)]
    [InlineData("sensor.Power", false)]
    [InlineData("switch.power", false)]
    [InlineData("sensor.", false)]
    [InlineData("sensor.a b", false)]
    [InlineData("", false)]
    public void IsSensor_AcceptsEntityIdsOfSensors(string sensor, bool expected) =>
        Assert.Equal(expected, HaRules.IsSensor(sensor));

    [Theory]
    [InlineData("12.5", "kWh", Unit.KilowattHour, "12.5")]
    [InlineData("12500", "Wh", Unit.KilowattHour, "12.5")]
    [InlineData("12.5", "MWh", Unit.KilowattHour, "12500")]
    [InlineData("12500", "kWh", Unit.MegawattHour, "12.5")]
    [InlineData("1234", "L", Unit.CubicMetre, "1.234")]
    [InlineData("8.25", "m³", Unit.CubicMetre, "8.25")]
    [InlineData("8.25", null, Unit.CubicMetre, "8.25")]
    [InlineData("21", "°C", Unit.KilowattHour, null)]
    [InlineData("5", "kWh", Unit.CubicMetre, null)]
    public void ToMeterUnit_ConvertsOrRefuses(string value, string? haUnit, Unit meter, string? expected) =>
        Assert.Equal(
            expected is null ? null : decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            HaUnitConversion.ToMeterUnit(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture), haUnit, meter));
}
