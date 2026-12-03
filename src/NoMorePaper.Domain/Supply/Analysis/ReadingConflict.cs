namespace NoMorePaper.Domain.Supply.Analysis;

/// <summary>
/// A second value for a meter and day (ADR-0029): the same or a stronger source replaces the stored value
/// (<see cref="ReadingPriority"/>: Manual › Invoice › Photo › HomeAssistant), a weaker one does not; nothing is
/// overwritten silently, because two sources that disagree much mark the reading "to be checked". The same source
/// again (e.g. Home Assistant sending the day's last value) replaces without conflict.
/// </summary>
/// <remarks>
/// The tolerance is absolute, in the meter's unit, not a share of the meter value: a meter value is cumulative, so a
/// share of it grows with the meter's age and would hide a misread digit on an old meter. Two values of the same day
/// may honestly differ by up to one day's consumption (read in the morning, sent at night), hence
/// <see cref="ToleranceFor"/>.
/// </remarks>
public static class ReadingConflict
{
    /// <summary>The smallest tolerance, and the one without history: 1 kWh, 1 m³ or 0.001 MWh (1 kWh).</summary>
    public static decimal MinimumTolerance(Unit unit) => unit switch
    {
        Unit.KilowattHour or Unit.CubicMetre => 1m,
        Unit.MegawattHour => 0.001m,
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unknown unit."),
    };

    /// <summary>Decides about <paramref name="incomingValue"/> from <paramref name="incomingSource"/> for the day of <paramref name="existing"/>.</summary>
    /// <param name="tolerance">Largest difference in the meter's unit that is no conflict, from <see cref="ToleranceFor"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The tolerance is negative, or the source is unknown.</exception>
    public static ReadingDecision Decide(Reading existing, ReadingSource incomingSource, decimal incomingValue, decimal tolerance)
    {
        ArgumentNullException.ThrowIfNull(existing);
        var differs = Differs(existing.Value, incomingValue, tolerance);
        var replace = ReadingPriority.Replaces(incomingSource, existing.Source);
        return new ReadingDecision(replace, differs && incomingSource != existing.Source);
    }

    /// <summary>Whether two meter values differ by more than <paramref name="tolerance"/> (in the meter's unit).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The tolerance is negative.</exception>
    public static bool Differs(decimal first, decimal second, decimal tolerance)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tolerance);
        return Math.Abs(first - second) > tolerance;
    }

    /// <summary>
    /// The tolerance for <paramref name="day"/> on a meter counting <paramref name="unit"/>: the median daily consumption
    /// of the <see cref="HighUsageDetector.WindowDays"/> days before it, at least <see cref="MinimumTolerance"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The unit is unknown.</exception>
    public static decimal ToleranceFor(IEnumerable<DailyUsage> usage, DateOnly day, Unit unit)
    {
        ArgumentNullException.ThrowIfNull(usage);
        var minimum = MinimumTolerance(unit);
        var first = day.AddDays(-HighUsageDetector.WindowDays);
        var window = usage.Where(entry => entry.Day >= first && entry.Day < day).Select(entry => entry.Amount).ToList();
        return window.Count == 0 ? minimum : Math.Max(minimum, HighUsageDetector.Median(window));
    }
}
