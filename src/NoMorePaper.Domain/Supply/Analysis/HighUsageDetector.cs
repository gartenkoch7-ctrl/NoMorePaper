namespace NoMorePaper.Domain.Supply.Analysis;

/// <summary>
/// Unusually high consumption (ADR-0029, hints; only with daily values from Home Assistant): a day counts when it used
/// more than factor × the median of the <see cref="WindowDays"/> days before it (setting, factory default 3). Without
/// <see cref="MinimumDays"/> days in the window, or with a median of 0, there is no baseline and no day counts.
/// </summary>
public static class HighUsageDetector
{
    /// <summary>Factory default of the factor.</summary>
    public const decimal DefaultFactor = 3m;

    /// <summary>Largest factor accepted.</summary>
    public const decimal MaxFactor = 100m;

    /// <summary>Days before a day whose median is the baseline.</summary>
    public const int WindowDays = 30;

    /// <summary>Fewest days with a value in the window for a baseline.</summary>
    public const int MinimumDays = 7;

    private const int RatioDecimalPlaces = 2;

    /// <summary>Whether <paramref name="day"/> used unusually much, judged against the days before it in <paramref name="usage"/>.</summary>
    /// <returns>The day with its baseline, or <c>null</c> when it has no value, no baseline, or is not high.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The factor is 1 or less, or above <see cref="MaxFactor"/>.</exception>
    public static HighUsageDay? Check(IEnumerable<DailyUsage> usage, DateOnly day, decimal factor = DefaultFactor)
    {
        ArgumentNullException.ThrowIfNull(usage);
        RequireFactor(factor);
        var list = usage as IReadOnlyCollection<DailyUsage> ?? [.. usage];
        var today = list.LastOrDefault(entry => entry.Day == day);
        return today is null ? null : Judge(list, today, factor);
    }

    /// <summary>Every day in <paramref name="usage"/> that used unusually much, ordered by day.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The factor is 1 or less, or above <see cref="MaxFactor"/>.</exception>
    public static IReadOnlyList<HighUsageDay> Detect(IEnumerable<DailyUsage> usage, decimal factor = DefaultFactor)
    {
        ArgumentNullException.ThrowIfNull(usage);
        RequireFactor(factor);
        var list = usage.OrderBy(entry => entry.Day).ToList();
        return [.. list.Select(entry => Judge(list, entry, factor)).OfType<HighUsageDay>()];
    }

    /// <summary>The middle value; the mean of the two middle values for an even count.</summary>
    /// <exception cref="ArgumentException">There are no values.</exception>
    public static decimal Median(IEnumerable<decimal> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var sorted = values.Order().ToList();
        if (sorted.Count == 0)
        {
            throw new ArgumentException("No values.", nameof(values));
        }

        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2m;
    }

    private static HighUsageDay? Judge(IReadOnlyCollection<DailyUsage> usage, DailyUsage day, decimal factor)
    {
        var first = day.Day.AddDays(-WindowDays);
        var window = usage.Where(entry => entry.Day >= first && entry.Day < day.Day).Select(entry => entry.Amount).ToList();
        if (window.Count < MinimumDays)
        {
            return null;
        }

        var median = Median(window);
        if (median <= 0m || day.Amount <= factor * median)
        {
            return null;
        }

        var ratio = decimal.Round(day.Amount / median, RatioDecimalPlaces, MidpointRounding.AwayFromZero);
        return new HighUsageDay(day.Day, day.Amount, median, ratio);
    }

    private static void RequireFactor(decimal factor)
    {
        if (factor is <= 1m or > MaxFactor)
        {
            throw new ArgumentOutOfRangeException(nameof(factor), factor, $"Above 1, at most {MaxFactor}.");
        }
    }
}
