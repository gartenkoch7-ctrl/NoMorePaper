using NoMorePaper.Application.Recognition;
using Xunit;

namespace NoMorePaper.Application.Tests.Deadlines;

public sealed class DayMonthNotationTests
{
    [Theory]
    [InlineData("Bitte zahlen Sie bis zum 15.12.2026.")]
    [InlineData("zahlbar bis 15.12.")]
    [InlineData("fällig am 15. 12. 26")]
    [InlineData("Frist: 15/12/2026")]
    [InlineData("Due 2026-12-15")]
    [InlineData("bis zum 15. Dezember")]
    [InlineData("bis 15 Dez. 2026")]
    [InlineData("spätestens 15.DEZEMBER")]
    [InlineData("due on December 15, 2026")]
    [InlineData("due Dec. 15th")]
    [InlineData("by the 15th of December")]
    [InlineData("by 15th December")]
    public void AppearsIn_FindsTheDay_InGermanAndEnglishNotation(string text) =>
        Assert.True(DayMonthNotation.AppearsIn(15, 12, text));

    [Theory]
    [InlineData("Termin am 05.03.2027", 5, 3)]
    [InlineData("Termin am 5.3.", 5, 3)]
    [InlineData("bis 1. März", 1, 3)]
    [InlineData("bis 1. Maerz", 1, 3)]
    [InlineData("gültig bis 30. Sept. 2031", 30, 9)]
    [InlineData("until 3 May", 3, 5)]
    [InlineData("12/05/2026", 5, 12)]
    [InlineData("12/05/2026", 12, 5)]
    public void AppearsIn_IgnoresLeadingZeros_AndShortMonthNames(string text, int day, int month) =>
        Assert.True(DayMonthNotation.AppearsIn(day, month, text));

    [Theory]
    [InlineData("Rechnung vom 01.11.2026, Betrag 84,20 EUR")]
    [InlineData("Dezember 2026")]
    [InlineData("Gewicht 15.12 kg")]
    [InlineData("3/4 Liter")]
    [InlineData("115.12.2026")]
    [InlineData("15 Tage")]
    [InlineData("2. Mahnung")]
    public void AppearsIn_DoesNotFindADayTheTextDoesNotName(string text) =>
        Assert.False(DayMonthNotation.AppearsIn(15, 12, text));

    [Theory]
    [InlineData("Dezember", 12)]
    [InlineData("dez", 12)]
    [InlineData("Sept", 9)]
    [InlineData("MÄRZ", 3)]
    [InlineData("Mai", 5)]
    [InlineData("June", 6)]
    [InlineData("Oct", 10)]
    public void MonthOf_ReadsGermanAndEnglishNames(string word, int month) =>
        Assert.Equal(month, DayMonthNotation.MonthOf(word));

    [Theory]
    [InlineData("Ma")]
    [InlineData("Mahnung")]
    [InlineData("Main")]
    [InlineData("Tage")]
    public void MonthOf_RefusesOtherWords(string word) =>
        Assert.Null(DayMonthNotation.MonthOf(word));

    [Fact]
    public void Mentions_SkipsNumbersThatAreNoDate() =>
        Assert.Empty(DayMonthNotation.Mentions("32.13. und 00.00. und 2026-13-40"));
}
