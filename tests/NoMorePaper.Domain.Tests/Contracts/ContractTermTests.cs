using NoMorePaper.Domain.Contracts;
using Xunit;

namespace NoMorePaper.Domain.Tests.Contracts;

public sealed class ContractTermTests
{
    private static readonly NoticePeriod s_threeMonths = new(3, NoticeUnit.Months);

    [Theory]
    [InlineData("2026-01-01", 12, "2026-12-31")]
    [InlineData("2027-01-31", 1, "2027-02-28")]
    [InlineData("2028-01-31", 1, "2028-02-29")]
    [InlineData("2027-01-30", 1, "2027-02-28")]
    [InlineData("2027-03-01", 12, "2028-02-29")]
    [InlineData("2027-03-15", 24, "2029-03-14")]
    public void EndAfter_IsTheDayBefore_OrTheLastDayOfAShortMonth(string start, int months, string end) =>
        Assert.Equal(Day(end), new ContractTerm(Day(start), months, 0).EndAfter(months));

    [Theory]
    [InlineData("2026-12-31", 3, NoticeUnit.Months, "2026-09-30")]
    [InlineData("2027-02-28", 1, NoticeUnit.Months, "2027-01-31")]
    [InlineData("2028-04-30", 2, NoticeUnit.Months, "2028-02-29")]
    [InlineData("2027-03-30", 1, NoticeUnit.Months, "2027-02-27")]
    [InlineData("2026-12-31", 6, NoticeUnit.Weeks, "2026-11-19")]
    [InlineData("2026-12-31", 14, NoticeUnit.Days, "2026-12-17")]
    [InlineData("2026-12-31", 0, NoticeUnit.Days, "2026-12-31")]
    public void LastDayToCancel_CountsBackFromTheEnd(string end, int value, NoticeUnit unit, string lastDay) =>
        Assert.Equal(Day(lastDay), new NoticePeriod(value, unit).LastDayToCancel(Day(end)));

    [Theory]
    [InlineData(-1, NoticeUnit.Days)]
    [InlineData(NoticePeriod.MaxDays + 1, NoticeUnit.Days)]
    [InlineData(NoticePeriod.MaxWeeks + 1, NoticeUnit.Weeks)]
    [InlineData(NoticePeriod.MaxMonths + 1, NoticeUnit.Months)]
    [InlineData(1, (NoticeUnit)99)]
    public void NoticePeriod_RejectsValuesOutOfRange(int value, NoticeUnit unit) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new NoticePeriod(value, unit));

    [Theory]
    [InlineData("2026-06-01", "2026-09-30", "2026-12-31")]
    [InlineData("2026-09-30", "2026-09-30", "2026-12-31")]
    [InlineData("2026-10-01", "2027-09-30", "2027-12-31")]
    [InlineData("2030-01-15", "2030-09-30", "2030-12-31")]
    public void NextCancellation_IsTheFirstEndWhoseLastDayIsStillAhead(string today, string lastDay, string endsOn)
    {
        var term = new ContractTerm(new DateOnly(2025, 1, 1), 24, 12);

        Assert.Equal(new CancellationWindow(Day(lastDay), Day(endsOn)), term.NextCancellation(s_threeMonths, Day(today)));
    }

    [Theory]
    [InlineData("2026-11-30", 3, 1, "2027-03-01", "2027-03-31")]
    [InlineData("2028-02-29", 12, 12, "2031-03-01", "2032-02-29")]
    [InlineData("2027-01-31", 1, 1, "2027-03-01", "2027-03-31")]
    [InlineData("1900-01-01", 0, 1, "2026-06-15", "2026-06-30")]
    public void NextCancellation_CountsEachRenewalFromThePreviousEnd(string start, int initial, int renewal, string today, string endsOn)
    {
        var term = new ContractTerm(Day(start), initial, renewal);

        Assert.Equal(
            new CancellationWindow(Day(endsOn), Day(endsOn)),
            term.NextCancellation(new NoticePeriod(0, NoticeUnit.Days), Day(today)));
    }

    [Fact]
    public void NextCancellation_WithoutFirstTerm_StartsAfterTheFirstRenewal()
    {
        var term = new ContractTerm(new DateOnly(2027, 1, 1), 0, 1);

        Assert.Equal(
            new CancellationWindow(new DateOnly(2027, 1, 3), new DateOnly(2027, 1, 31)),
            term.NextCancellation(new NoticePeriod(4, NoticeUnit.Weeks), new DateOnly(2026, 12, 1)));
    }

    [Fact]
    public void NextCancellation_RunningOnWithoutFixedEnds_HasNone()
    {
        var runsOn = new ContractTerm(new DateOnly(2025, 1, 1), 12, 0);

        Assert.Equal(new DateOnly(2025, 9, 30), runsOn.NextCancellation(s_threeMonths, new DateOnly(2025, 3, 1))?.LastDay);
        Assert.Null(runsOn.NextCancellation(s_threeMonths, new DateOnly(2025, 10, 1)));
        Assert.Null(new ContractTerm(new DateOnly(2025, 1, 1), 0, 0).NextCancellation(s_threeMonths, new DateOnly(2024, 1, 1)));
        Assert.Throws<ArgumentNullException>(() => runsOn.NextCancellation(null!, new DateOnly(2025, 1, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => runsOn.EndAfter(0));
    }

    [Fact]
    public void NextCancellation_BeyondTheLastYear_HasNone() =>
        Assert.Null(new ContractTerm(new DateOnly(2200, 1, 1), 12, 12).NextCancellation(s_threeMonths, new DateOnly(2205, 1, 1)));

    [Theory]
    [InlineData("1899-12-31", 12, 12)]
    [InlineData("2201-01-01", 12, 12)]
    [InlineData("2026-01-01", -1, 12)]
    [InlineData("2026-01-01", ContractTerm.MaxMonths + 1, 12)]
    [InlineData("2026-01-01", 12, -1)]
    [InlineData("2026-01-01", 12, ContractTerm.MaxMonths + 1)]
    public void ContractTerm_RejectsValuesOutOfRange(string start, int initial, int renewal) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ContractTerm(Day(start), initial, renewal));

    private static DateOnly Day(string value) => DateOnly.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
