namespace NoMorePaper.Domain.Supply.Analysis;

/// <summary>What was consumed on one day, in the meter's unit (<see cref="DailyUsageSeries.From"/>).</summary>
public sealed record DailyUsage(DateOnly Day, decimal Amount);
