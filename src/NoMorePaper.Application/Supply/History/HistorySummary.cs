namespace NoMorePaper.Application.Supply.History;

/// <summary>The text summary of the selected figure: from its first to its last point ("stieg von … auf …, das sind +12 %").</summary>
/// <param name="FirstFrom">First day of the first point with the figure.</param>
/// <param name="LastFrom">First day of the last point with the figure.</param>
/// <param name="Total">The sum of all points, for consumption; <c>null</c> for prices.</param>
/// <param name="Count">Points with the figure, at least 2.</param>
public sealed record HistorySummary(
    DateOnly FirstFrom, decimal FirstValue, DateOnly LastFrom, decimal LastValue, HistoryChange Change, decimal? Total, int Count);
