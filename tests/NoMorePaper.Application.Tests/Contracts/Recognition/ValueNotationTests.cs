using NoMorePaper.Application.Contracts.Recognition;
using Xunit;

namespace NoMorePaper.Application.Tests.Contracts.Recognition;

public sealed class ValueNotationTests
{
    [Theory]
    [InlineData("31.2", "Arbeitspreis 31,20 ct/kWh")]
    [InlineData("0.312", "Arbeitspreis 0,3120 €/kWh")]
    [InlineData("3250", "Verbrauch: 3.250 kWh")]
    [InlineData("3250", "Verbrauch: 3250 kWh")]
    [InlineData("3250", "Consumption: 3,250 kWh")]
    [InlineData("12345.6", "Zählerstand 12.345,6 m³")]
    [InlineData("45231", "Stand 45231")]
    [InlineData("19", "inkl. 19 % MwSt.")]
    [InlineData("0.25", "unit rate 0.25 per kWh")]
    public void AppearsIn_FindsThePrintedNotation(string value, string text) =>
        Assert.True(ValueNotation.AppearsIn(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture), text));

    [Theory]
    [InlineData("31.2", "Arbeitspreis 131,20 ct/kWh")]
    [InlineData("31.2", "Arbeitspreis 31,25 ct/kWh")]
    [InlineData("250", "Verbrauch: 3.250 kWh")]
    [InlineData("3250", "Verbrauch: 3.251 kWh")]
    [InlineData("12", "Stand 2026")]
    [InlineData("0.0000001", "0,0000001")]
    public void AppearsIn_IgnoresOtherAndLongerNumbers(string value, string text) =>
        Assert.False(ValueNotation.AppearsIn(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture), text));
}
