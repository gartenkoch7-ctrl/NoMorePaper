namespace NoMorePaper.Application.Supply.History;

/// <summary>The change per point and the text summary of the selected figure. Pure logic.</summary>
public static class HistoryTrend
{
    /// <summary>
    /// Each point with its change over the last earlier point that has the figure; a point without the figure, and
    /// the first one with it, have none.
    /// </summary>
    public static IReadOnlyList<HistoryPoint> Points(IReadOnlyList<PeriodFigures> figures, HistoryView view)
    {
        ArgumentNullException.ThrowIfNull(figures);
        var points = new List<HistoryPoint>(figures.Count);
        decimal? before = null;
        foreach (var period in figures)
        {
            var value = period.ValueOf(view);
            points.Add(new HistoryPoint(period, value is { } now && before is { } then ? HistoryChange.Between(then, now) : null));
            before = value ?? before;
        }

        return points;
    }

    /// <summary>From the first to the last point with the figure; consumption also gets its total.</summary>
    /// <returns><c>null</c> with fewer than two points that have the figure: there is no development to tell.</returns>
    public static HistorySummary? Summary(IReadOnlyList<PeriodFigures> figures, HistoryView view)
    {
        ArgumentNullException.ThrowIfNull(figures);
        var known = figures.Where(period => period.ValueOf(view) is not null).ToList();
        if (known.Count < 2)
        {
            return null;
        }

        var first = known[0].ValueOf(view)!.Value;
        var last = known[^1].ValueOf(view)!.Value;
        var total = view == HistoryView.Consumption ? known.Sum(period => period.Consumption!.Value) : (decimal?)null;
        return new HistorySummary(
            known[0].Period.From, first, known[^1].Period.From, last, HistoryChange.Between(first, last), total, known.Count);
    }
}
