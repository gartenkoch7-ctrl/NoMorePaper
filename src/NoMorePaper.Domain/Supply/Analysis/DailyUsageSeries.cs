namespace NoMorePaper.Domain.Supply.Analysis;

/// <summary>Turns meter values into what was consumed per day.</summary>
public static class DailyUsageSeries
{
    /// <summary>Decimal places of a daily amount.</summary>
    public const int DecimalPlaces = 6;

    /// <summary>
    /// The consumption of each day after the first reading, ordered by day: the difference to the reading before,
    /// spread evenly over the days in between when days are missing. A meter value lower than the one before
    /// (meter replaced or misread) gives no days for that gap.
    /// </summary>
    public static IReadOnlyList<DailyUsage> From(IEnumerable<Reading> readings)
    {
        ArgumentNullException.ThrowIfNull(readings);
        var ordered = readings.OrderBy(reading => reading.Day).ToList();
        var usage = new List<DailyUsage>();
        for (var i = 1; i < ordered.Count; i++)
        {
            var days = ordered[i].Day.DayNumber - ordered[i - 1].Day.DayNumber;
            var difference = ordered[i].Value - ordered[i - 1].Value;
            if (days <= 0 || difference < 0m)
            {
                continue;
            }

            var perDay = decimal.Round(difference / days, DecimalPlaces, MidpointRounding.AwayFromZero);
            for (var day = 1; day <= days; day++)
            {
                usage.Add(new DailyUsage(ordered[i - 1].Day.AddDays(day), perDay));
            }
        }

        return usage;
    }
}
