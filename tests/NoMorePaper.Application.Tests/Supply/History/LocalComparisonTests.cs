using NoMorePaper.Application.Supply.History;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Supply.History;

public sealed class LocalComparisonTests
{
    private static readonly DateOnly s_today = new(2026, 12, 14);

    private static readonly TariffPrice[] s_tariffs =
    [
        new(new DateOnly(2024, 1, 1), 0.25m),
        new(new DateOnly(2025, 1, 1), 0.30m),
        new(new DateOnly(2026, 3, 1), 0.336m),
        new(new DateOnly(2027, 1, 1), 0.40m),
    ];

    [Fact]
    public void TheTariffValidToday_IsCompared_WithThePreviousAndTheFirst()
    {
        var comparison = LocalComparison.Of(s_tariffs, [], HistoryView.WorkingPrice, null, s_today);

        Assert.Equal(s_tariffs[2], comparison.Current);
        Assert.Equal(s_tariffs[1], comparison.Previous);
        Assert.Equal(new HistoryChange(0.12m, HistoryDirection.Rose), comparison.SincePrevious);
        Assert.Equal(s_tariffs[0], comparison.First);
        Assert.Equal(new HistoryChange(0.344m, HistoryDirection.Rose), comparison.SinceFirst);
        Assert.Null(comparison.AgainstTarget);
    }

    [Fact]
    public void TheWorkingPrice_IsComparedWithTheTarget()
    {
        var comparison = LocalComparison.Of(s_tariffs, [], HistoryView.WorkingPrice, 0.30m, s_today);

        Assert.Equal(0.30m, comparison.TargetPrice);
        Assert.Equal(0.336m, comparison.ComparedPrice);
        Assert.False(comparison.ComparedIsEffective);
        Assert.Equal(new HistoryChange(0.12m, HistoryDirection.Rose), comparison.AgainstTarget);
    }

    [Fact]
    public void TheEffectiveView_ComparesTheLastEffectivePriceWithTheTarget()
    {
        PeriodFigures[] points =
        [
            Figures(new DateOnly(2026, 10, 1), 0.40m),
            Figures(new DateOnly(2026, 11, 1), 0.38m),
            Figures(new DateOnly(2026, 12, 1), null),
        ];

        var comparison = LocalComparison.Of(s_tariffs, points, HistoryView.EffectivePrice, 0.40m, s_today);

        Assert.Equal(0.38m, comparison.ComparedPrice);
        Assert.True(comparison.ComparedIsEffective);
        Assert.Equal(new HistoryChange(-0.05m, HistoryDirection.Fell), comparison.AgainstTarget);
    }

    [Fact]
    public void WithOnlyFutureTariffs_TheNewestIsCurrent()
    {
        TariffPrice[] future = [new(new DateOnly(2027, 1, 1), 0.40m), new(new DateOnly(2027, 6, 1), 0.42m)];

        var comparison = LocalComparison.Of(future, [], HistoryView.WorkingPrice, null, s_today);

        Assert.Equal(future[1], comparison.Current);
        Assert.Equal(future[0], comparison.Previous);
        Assert.Null(comparison.First);
    }

    [Fact]
    public void AnEndedTariff_IsNotCurrentWhileAnotherIsValid()
    {
        TariffPrice[] tariffs =
        [
            new(new DateOnly(2025, 1, 1), 0.30m),
            new(new DateOnly(2026, 1, 1), 0.35m, new DateOnly(2026, 6, 30)),
        ];

        var comparison = LocalComparison.Of(tariffs, [], HistoryView.WorkingPrice, null, s_today);

        Assert.Equal(tariffs[0], comparison.Current);
        Assert.Null(comparison.Previous);
    }

    [Fact]
    public void WhenAllTariffsEnded_TheNewestThatBeganIsCurrent()
    {
        TariffPrice[] tariffs =
        [
            new(new DateOnly(2024, 1, 1), 0.30m, new DateOnly(2024, 12, 31)),
            new(new DateOnly(2025, 1, 1), 0.33m, new DateOnly(2025, 12, 31)),
            new(new DateOnly(2027, 1, 1), 0.40m),
        ];

        var comparison = LocalComparison.Of(tariffs, [], HistoryView.WorkingPrice, null, s_today);

        Assert.Equal(tariffs[1], comparison.Current);
        Assert.Equal(tariffs[0], comparison.Previous);
    }

    [Fact]
    public void TheEffectiveView_SkipsTheRunningMonth()
    {
        PeriodFigures[] points =
        [
            Figures(new DateOnly(2026, 11, 1), 0.38m),
            Figures(new DateOnly(2026, 12, 1), 0.90m) with { Partial = true },
        ];

        var comparison = LocalComparison.Of(s_tariffs, points, HistoryView.EffectivePrice, 0.40m, s_today);

        Assert.Equal(0.38m, comparison.ComparedPrice);
    }

    [Fact]
    public void TheFirstTariff_IsOnlyNamedWhenItIsNotThePreviousOne()
    {
        var comparison = LocalComparison.Of(s_tariffs[..2], [], HistoryView.WorkingPrice, null, s_today);

        Assert.Equal(s_tariffs[1], comparison.Current);
        Assert.Equal(s_tariffs[0], comparison.Previous);
        Assert.Null(comparison.First);
        Assert.Null(comparison.SinceFirst);
    }

    [Fact]
    public void WithoutTariffs_NothingIsCompared()
    {
        var comparison = LocalComparison.Of([], [], HistoryView.WorkingPrice, 0.30m, s_today);

        Assert.Null(comparison.Current);
        Assert.Null(comparison.Previous);
        Assert.Null(comparison.ComparedPrice);
        Assert.Null(comparison.AgainstTarget);
        Assert.Equal(0.30m, comparison.TargetPrice);
    }

    private static PeriodFigures Figures(DateOnly from, decimal? effective) =>
        new(new BillingPeriod(from, from.AddMonths(1).AddDays(-1)), null, 0.30m, 10m, effective, null, false);
}
