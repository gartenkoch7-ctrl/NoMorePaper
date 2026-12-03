namespace NoMorePaper.Contracts.Supply;

/// <summary>What the text summary says about the selected figure: from the first to the last point that has it.</summary>
/// <param name="FirstFrom">First day of the first point with the figure.</param>
/// <param name="LastFrom">First day of the last point with the figure.</param>
/// <param name="Total">The sum over all points, for consumption only; <c>null</c> for prices.</param>
/// <param name="Count">Number of points with the figure, at least 2.</param>
public sealed record HistorySummaryDto(
    DateOnly FirstFrom, decimal FirstValue, DateOnly LastFrom, decimal LastValue, HistoryChangeDto Change, decimal? Total, int Count);
