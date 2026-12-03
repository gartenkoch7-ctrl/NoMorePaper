using NoMorePaper.Application.Supply.History;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Supply.History;

public sealed class HistoryTrendTests
{
    [Fact]
    public void EachPoint_ChangesOverTheLastEarlierPointWithTheFigure()
    {
        PeriodFigures[] figures = [Month(1, 0.30m), Month(2, null), Month(3, 0.336m), Month(4, 0.336m)];

        var points = HistoryTrend.Points(figures, HistoryView.WorkingPrice);

        Assert.Null(points[0].Change);
        Assert.Null(points[1].Change);
        Assert.Equal(new HistoryChange(0.12m, HistoryDirection.Rose), points[2].Change);
        Assert.Equal(HistoryDirection.Same, points[3].Change!.Direction);
    }

    [Fact]
    public void TheSummary_GoesFromTheFirstToTheLastPointWithTheFigure()
    {
        PeriodFigures[] figures = [Month(1, null), Month(2, 0.30m), Month(3, 0.32m), Month(4, 0.336m), Month(5, null)];

        var summary = HistoryTrend.Summary(figures, HistoryView.WorkingPrice);

        Assert.NotNull(summary);
        Assert.Equal(new DateOnly(2026, 2, 1), summary.FirstFrom);
        Assert.Equal(0.30m, summary.FirstValue);
        Assert.Equal(new DateOnly(2026, 4, 1), summary.LastFrom);
        Assert.Equal(0.336m, summary.LastValue);
        Assert.Equal(new HistoryChange(0.12m, HistoryDirection.Rose), summary.Change);
        Assert.Null(summary.Total);
        Assert.Equal(3, summary.Count);
    }

    [Fact]
    public void TheConsumptionSummary_HasTheTotal()
    {
        PeriodFigures[] figures = [Month(1, null, 300m), Month(2, null, 250m), Month(3, null, null)];

        var summary = HistoryTrend.Summary(figures, HistoryView.Consumption);

        Assert.Equal(550m, summary!.Total);
        Assert.Equal(HistoryDirection.Fell, summary.Change.Direction);
    }

    [Fact]
    public void WithFewerThanTwoValues_ThereIsNoSummary()
    {
        Assert.Null(HistoryTrend.Summary([Month(1, 0.30m), Month(2, null)], HistoryView.WorkingPrice));
        Assert.Null(HistoryTrend.Summary([], HistoryView.WorkingPrice));
    }

    [Fact]
    public void TheViewPicksTheFigure()
    {
        var figures = new PeriodFigures(Period(1), 100m, 0.30m, 12m, 0.42m, null, false);

        Assert.Equal(0.30m, figures.ValueOf(HistoryView.WorkingPrice));
        Assert.Equal(0.42m, figures.ValueOf(HistoryView.EffectivePrice));
        Assert.Equal(100m, figures.ValueOf(HistoryView.Consumption));
    }

    private static PeriodFigures Month(int month, decimal? working, decimal? consumption = null) =>
        new(Period(month), consumption, working, working is null ? null : 10m, null, null, false);

    private static BillingPeriod Period(int month)
    {
        var from = new DateOnly(2026, month, 1);
        return new BillingPeriod(from, from.AddMonths(1).AddDays(-1));
    }
}
