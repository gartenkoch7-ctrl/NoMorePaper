using System.Globalization;
using NoMorePaper.Web.Client.Readings;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Readings;

/// <summary>Typing a meter value by hand: the language's number format, no sign, at most three decimal places.</summary>
public sealed class ReadingInputTests
{
    private static readonly CultureInfo s_german = CultureInfo.GetCultureInfo("de-DE");
    private static readonly CultureInfo s_english = CultureInfo.GetCultureInfo("en-US");

    [Theory]
    [InlineData("12.874,5", "de-DE", 12874.5)]
    [InlineData("12874,5", "de-DE", 12874.5)]
    [InlineData("0", "de-DE", 0)]
    [InlineData(" 7,125 ", "de-DE", 7.125)]
    [InlineData("12,874.5", "en-US", 12874.5)]
    [InlineData("12874.5", "en-US", 12874.5)]
    public void ReadsTheNumberFormatOfTheLanguage(string text, string culture, double expected)
    {
        Assert.True(ReadingInput.TryParse(text, CultureInfo.GetCultureInfo(culture), out var value));
        Assert.Equal((decimal)expected, value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("12 kWh")]
    [InlineData("1e5")]
    [InlineData("1,2345")]
    [InlineData("1000000000")]
    [InlineData("4711.5")]
    [InlineData("1.2.3")]
    [InlineData("12.87,5")]
    public void RefusesWhatIsNoMeterValue(string text) =>
        Assert.False(ReadingInput.TryParse(text, s_german, out _));

    [Fact]
    public void AMissingText_IsRefused() =>
        Assert.False(ReadingInput.TryParse(null, s_german, out _));

    [Fact]
    public void TheLargestValue_IsTaken() =>
        Assert.True(ReadingInput.TryParse("999999999,999", s_german, out var value) && value == ReadingInput.Largest);

    [Fact]
    public void FormatsInTheLanguage_WithoutTrailingZeros()
    {
        Assert.Equal("12.874", ReadingInput.Format(12874m, s_german));
        Assert.Equal("12,874.5", ReadingInput.Format(12874.500m, s_english));
        Assert.Equal("0,125", ReadingInput.Format(0.125m, s_german));
    }

    [Fact]
    public void WhatIsFormatted_CanBeReadBack()
    {
        var text = ReadingInput.Format(12874.5m, s_german);

        Assert.True(ReadingInput.TryParse(text, s_german, out var value));
        Assert.Equal(12874.5m, value);
    }
}
