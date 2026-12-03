using NoMorePaper.Domain.Supply.Readings;
using Xunit;

namespace NoMorePaper.Domain.Tests.Supply.Readings;

/// <summary>The text of invented meter photos (what the OCR plausibly reads); only ever a proposal.</summary>
public sealed class MeterPhotoReaderTests
{
    [Theory]
    [InlineData("1ISK0047118293\n012874 kWh\n230 V 50 Hz", null, "12874")]
    [InlineData("Zähler 00123,4 m3", null, "123.4")]
    [InlineData("Baujahr 2019\n048215", null, "48215")]
    [InlineData("48215\n47980", "48100", "48215")]
    [InlineData("48215 47980", "48300", "48215")]
    [InlineData("A 12 B 7", null, null)]
    [InlineData("", null, null)]
    [InlineData(null, null, null)]
    public void Propose_PicksTheDisplayValue(string? text, string? last, string? expected) =>
        Assert.Equal(Number(expected), MeterPhotoReader.Propose(text, Number(last)));

    private static decimal? Number(string? text) => text is null ? null : decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void Propose_KeepsAYearIfItIsAllThereIs() =>
        Assert.Equal(2019m, MeterPhotoReader.Propose("2019", null));

    [Fact]
    public void Propose_IgnoresLongerRunsThanAMeterHas() =>
        Assert.Equal(12345m, MeterPhotoReader.Propose("1234567890123 12345", null));
}
