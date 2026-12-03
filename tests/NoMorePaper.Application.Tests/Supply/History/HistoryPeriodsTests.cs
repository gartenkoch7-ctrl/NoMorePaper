using NoMorePaper.Application.Supply.History;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Supply.History;

public sealed class HistoryPeriodsTests
{
    private static readonly DateOnly s_today = new(2026, 12, 14);

    [Fact]
    public void TwelveMonths_AreTheLastTwelveCalendarMonths_TheCurrentOneCutOffAtToday()
    {
        var (step, periods) = HistoryPeriods.For(HistoryRange.TwelveMonths, new DateOnly(2020, 1, 1), s_today);

        Assert.Equal(HistoryStep.Month, step);
        Assert.Equal(12, periods.Count);
        Assert.Equal(new BillingPeriod(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)), periods[0]);
        Assert.Equal(new BillingPeriod(new DateOnly(2026, 12, 1), s_today), periods[^1]);
    }

    [Fact]
    public void ThreeYears_AreThirtySixMonths()
    {
        var (step, periods) = HistoryPeriods.For(HistoryRange.ThreeYears, new DateOnly(2020, 1, 1), s_today);

        Assert.Equal(HistoryStep.Month, step);
        Assert.Equal(HistoryPeriods.MaxMonths, periods.Count);
        Assert.Equal(new DateOnly(2024, 1, 1), periods[0].From);
    }

    [Fact]
    public void ARange_StartsNoEarlierThanTheFirstKnownValue()
    {
        var (_, periods) = HistoryPeriods.For(HistoryRange.ThreeYears, new DateOnly(2026, 10, 17), s_today);

        Assert.Equal([new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 1)], periods.Select(period => period.From));
    }

    [Fact]
    public void All_ShowsMonthsUpToThirtySix()
    {
        var (step, periods) = HistoryPeriods.For(HistoryRange.All, new DateOnly(2024, 1, 20), s_today);

        Assert.Equal(HistoryStep.Month, step);
        Assert.Equal(36, periods.Count);
    }

    [Fact]
    public void All_OverMoreThanThirtySixMonths_ShowsYears()
    {
        var (step, periods) = HistoryPeriods.For(HistoryRange.All, new DateOnly(2023, 12, 31), s_today);

        Assert.Equal(HistoryStep.Year, step);
        Assert.Equal([2023, 2024, 2025, 2026], periods.Select(period => period.From.Year));
        Assert.Equal(new DateOnly(2023, 1, 1), periods[0].From);
        Assert.Equal(s_today, periods[^1].To);
    }

    [Fact]
    public void WithoutValues_ThereAreNoPeriods()
    {
        Assert.Empty(HistoryPeriods.For(HistoryRange.All, null, s_today).Periods);
        Assert.Empty(HistoryPeriods.For(HistoryRange.All, s_today.AddDays(1), s_today).Periods);
    }
}
