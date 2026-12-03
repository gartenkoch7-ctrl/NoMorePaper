using System.Globalization;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Supply.Alerts;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Supply.Alerts;

/// <summary>The form of the note settings: what is shown, what is sent, what is refused first.</summary>
public sealed class AlertSettingsFormTests
{
    private static readonly CultureInfo s_de = CultureInfo.GetCultureInfo("de-DE");

    [Fact]
    public void TheFormShowsTheSettingsInThePagesLanguage()
    {
        var form = AlertSettingsForm.From(new AlertSettingsDto(true, false, true, 3.5m, 25m), s_de);

        Assert.Equal(("3,5", "25", true, false, true), (form.Factor, form.Percent, form.PriceIncrease, form.HighUsage, form.Prepayment));
    }

    [Theory]
    [InlineData("3", "25", 3, 25)]
    [InlineData("3,5", "25", 3.5, 25)]
    [InlineData(" 3.5 ", " 40 ", 3.5, 40)]
    [InlineData("1,01", "1", 1.01, 1)]
    [InlineData("100", "500", 100, 500)]
    public void ValidNumbers_AreSent_WithEitherSeparator(string factor, string percent, double expectedFactor, double expectedPercent)
    {
        var form = new AlertSettingsForm { Factor = factor, Percent = percent, HighUsage = false };

        Assert.True(form.TryBuild(out var settings, out var bad));
        Assert.Null(bad);
        Assert.Equal(new AlertSettingsDto(true, false, true, (decimal)expectedFactor, (decimal)expectedPercent), settings);
    }

    [Theory]
    [InlineData("", "25", "factor")]
    [InlineData("abc", "25", "factor")]
    [InlineData("1", "25", "factor")]
    [InlineData("0,5", "25", "factor")]
    [InlineData("100,5", "25", "factor")]
    [InlineData("3,123", "25", "factor")]
    [InlineData("-3", "25", "factor")]
    [InlineData("3", "", "percent")]
    [InlineData("3", "0", "percent")]
    [InlineData("3", "501", "percent")]
    [InlineData("3", "12,5", "percent")]
    [InlineData("3", "-5", "percent")]
    [InlineData("0", "0", "factor")]
    public void AnInvalidNumber_IsRefused_NamingTheFirstWrongField(string factor, string percent, string field)
    {
        var form = new AlertSettingsForm { Factor = factor, Percent = percent };

        Assert.False(form.TryBuild(out var settings, out var bad));
        Assert.Null(settings);
        Assert.Equal(field, bad);
    }
}
