using System.Globalization;
using NoMorePaper.Domain.Deadlines;
using Xunit;

namespace NoMorePaper.Domain.Tests.Deadlines;

/// <summary>Every case of ADR-0028 F6: full date, day and month without year, relative spans.</summary>
public sealed class DeadlineDateTests
{
    private static readonly DateOnly s_documentDate = new(2026, 11, 20);

    [Fact]
    public void AFullDate_IsTakenAsItIs_EvenBeforeTheDocumentDate()
    {
        var date = new DateOnly(2026, 1, 5);

        Assert.Equal(date, DeadlineDate.Resolve(date, new RelativeSpan(14, RelativeUnit.Days), 15, 12, s_documentDate));
    }

    [Theory]
    [InlineData(15, 12, "2026-12-15")] // "bis 15. Dezember" later this year
    [InlineData(20, 11, "2026-11-20")] // the document date itself
    [InlineData(31, 1, "2027-01-31")] // gone by this year, so next year
    [InlineData(19, 11, "2027-11-19")]
    public void DayAndMonth_TakeTheNextSuchDay_OnOrAfterTheDocumentDate(int day, int month, string expected) =>
        Assert.Equal(Parse(expected), DeadlineDate.Resolve(null, null, day, month, s_documentDate));

    [Fact]
    public void DayAndMonth_WinOverARelativeSpan() =>
        Assert.Equal(new DateOnly(2026, 12, 15), DeadlineDate.Resolve(null, new RelativeSpan(1, RelativeUnit.Months), 15, 12, s_documentDate));

    [Theory]
    [InlineData(31, 4)]
    [InlineData(30, 2)]
    [InlineData(0, 5)]
    [InlineData(1, 13)]
    [InlineData(1, 0)]
    [InlineData(-3, 5)]
    public void ADayThatDoesNotExist_GivesNoDate(int day, int month) =>
        Assert.Null(DeadlineDate.Resolve(null, null, day, month, s_documentDate));

    [Fact]
    public void TheTwentyNinthOfFebruary_OnlyInALeapYear()
    {
        Assert.Equal(new DateOnly(2028, 2, 29), DeadlineDate.Resolve(null, null, 29, 2, new DateOnly(2027, 6, 1)));
        Assert.Null(DeadlineDate.Resolve(null, null, 29, 2, s_documentDate));
    }

    [Fact]
    public void ADayWithoutMonth_FallsBackToTheSpan() =>
        Assert.Equal(new DateOnly(2026, 12, 4), DeadlineDate.Resolve(null, new RelativeSpan(14, RelativeUnit.Days), 15, null, s_documentDate));

    [Theory]
    [InlineData(14, RelativeUnit.Days, "2026-12-04")] // "binnen 14 Tagen"
    [InlineData(2, RelativeUnit.Weeks, "2026-12-04")] // "innerhalb von zwei Wochen"
    [InlineData(1, RelativeUnit.Months, "2026-12-20")] // "binnen eines Monats"
    [InlineData(3, RelativeUnit.Months, "2027-02-20")]
    public void ARelativeSpan_CountsFromTheDocumentDate(int amount, RelativeUnit unit, string expected) =>
        Assert.Equal(Parse(expected), DeadlineDate.Resolve(null, new RelativeSpan(amount, unit), null, null, s_documentDate));

    [Fact]
    public void AMonthFromTheThirtyFirst_EndsOnTheLastDayOfTheShorterMonth() =>
        Assert.Equal(new DateOnly(2027, 2, 28), DeadlineDate.Resolve(null, new RelativeSpan(1, RelativeUnit.Months), null, null, new DateOnly(2027, 1, 31)));

    [Fact]
    public void Nothing_GivesNoDate() =>
        Assert.Null(DeadlineDate.Resolve(null, null, null, null, s_documentDate));

    [Theory]
    [InlineData(0, RelativeUnit.Days)]
    [InlineData(-1, RelativeUnit.Weeks)]
    [InlineData(3661, RelativeUnit.Days)]
    [InlineData(523, RelativeUnit.Weeks)]
    [InlineData(123, RelativeUnit.Months)]
    [InlineData(1, (RelativeUnit)9)]
    public void RelativeSpan_RejectsSpansOutOfRange(int amount, RelativeUnit unit) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RelativeSpan(amount, unit));

    [Fact]
    public void RelativeSpan_AcceptsTenYears()
    {
        Assert.Equal(RelativeSpan.MaxDays, new RelativeSpan(RelativeSpan.MaxDays, RelativeUnit.Days).Amount);
        Assert.Equal(122, new RelativeSpan(122, RelativeUnit.Months).Amount);
        Assert.Equal(new RelativeSpan(2, RelativeUnit.Weeks), new RelativeSpan(2, RelativeUnit.Weeks));
    }

    private static DateOnly Parse(string value) => DateOnly.Parse(value, CultureInfo.InvariantCulture);
}
