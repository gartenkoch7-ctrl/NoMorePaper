namespace NoMorePaper.Domain.Supply.Readings;

/// <summary>Decides the <see cref="ReadingStatus"/> of a stored value from the meter's other values.</summary>
public static class ReadingStatusRule
{
    /// <param name="reading">The value to classify.</param>
    /// <param name="all">All values of the same meter, including <paramref name="reading"/>.</param>
    /// <param name="conflictDay">The day of the value it contradicts; <c>null</c> unless the result is <see cref="ReadingStatus.Contradiction"/>.</param>
    public static ReadingStatus Of(Reading reading, IEnumerable<Reading> all, out DateOnly? conflictDay)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(all);
        conflictDay = null;
        if (!reading.NeedsReview)
        {
            return ReadingStatus.Checked;
        }

        // Values of a meter never fall: a lower one on a later day (or a higher one on an earlier day) contradicts.
        var other = all
            .Where(found => found.Id != reading.Id
                && ((found.Day < reading.Day && found.Value > reading.Value) || (found.Day > reading.Day && found.Value < reading.Value)))
            .OrderBy(found => Math.Abs(found.Day.DayNumber - reading.Day.DayNumber))
            .FirstOrDefault();
        conflictDay = other?.Day;
        return other is null ? ReadingStatus.ToCheck : ReadingStatus.Contradiction;
    }
}
