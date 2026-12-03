namespace NoMorePaper.Domain.Supply.Analysis;

/// <summary>A day with unusually high consumption (<see cref="HighUsageDetector"/>).</summary>
/// <param name="Amount">What was consumed that day.</param>
/// <param name="Median">The median of the days before it in the window.</param>
/// <param name="Ratio">Amount divided by median, rounded to two decimal places, e.g. 4.25.</param>
public sealed record HighUsageDay(DateOnly Day, decimal Amount, decimal Median, decimal Ratio);
