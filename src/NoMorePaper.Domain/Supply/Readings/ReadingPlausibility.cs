using NoMorePaper.Domain.Supply.Analysis;

namespace NoMorePaper.Domain.Supply.Readings;

/// <summary>
/// Checks a new meter value against the meter's other values before it is stored (ADR-0029): a meter counts up, and
/// consumption between two values stays near what the days before show. A finding is a question to the person
/// entering the value ("really?"), never a reason to drop it: meters are replaced and misreads happen both ways.
/// </summary>
public static class ReadingPlausibility
{
    /// <summary>How many times the usual consumption per day may be consumed per day before it is "unusually large".</summary>
    public const decimal JumpFactor = 10m;

    /// <summary>The finding for <paramref name="value"/> on <paramref name="day"/>.</summary>
    /// <param name="others">The meter's other values, without the one of <paramref name="day"/> that a new value would replace.</param>
    public static PlausibilityFinding Assess(IEnumerable<Reading> others, DateOnly day, decimal value, Unit unit)
    {
        ArgumentNullException.ThrowIfNull(others);
        var all = others.Where(reading => reading.Day != day).OrderBy(reading => reading.Day).ToList();
        var previous = all.LastOrDefault(reading => reading.Day < day);
        var next = all.FirstOrDefault(reading => reading.Day > day);

        if (previous is not null && value < previous.Value)
        {
            return new PlausibilityFinding(PlausibilityKind.LowerThanEarlier, previous.Day, previous.Value);
        }

        if (next is not null && value > next.Value)
        {
            return new PlausibilityFinding(PlausibilityKind.HigherThanLater, next.Day, next.Value);
        }

        if (previous is null)
        {
            return PlausibilityFinding.Plausible;
        }

        // Without two earlier values there is no "usual" yet: the first jump cannot be judged.
        var usage = DailyUsageSeries.From(all.Where(reading => reading.Day < day));
        if (usage.Count == 0)
        {
            return PlausibilityFinding.Plausible;
        }

        var usual = ReadingConflict.ToleranceFor(usage, day, unit);
        var allowed = usual * (day.DayNumber - previous.Day.DayNumber) * JumpFactor;
        return value - previous.Value > allowed
            ? new PlausibilityFinding(PlausibilityKind.UnusuallyLarge, previous.Day, previous.Value)
            : PlausibilityFinding.Plausible;
    }
}
