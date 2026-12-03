namespace NoMorePaper.Domain.Contracts;

/// <summary>
/// How long before the end of a term a cancellation has to arrive, e.g. "3 Monate zum Ende der Laufzeit" or
/// "6 Wochen".
/// </summary>
public sealed record NoticePeriod
{
    /// <summary>Longest notice accepted per unit: a year of days, a year of weeks, two years of months.</summary>
    public const int MaxDays = 366;

    /// <inheritdoc cref="MaxDays"/>
    public const int MaxWeeks = 52;

    /// <inheritdoc cref="MaxDays"/>
    public const int MaxMonths = 24;

    /// <exception cref="ArgumentOutOfRangeException">The value is negative or too long for its unit, or the unit is unknown.</exception>
    public NoticePeriod(int value, NoticeUnit unit)
    {
        var max = unit switch
        {
            NoticeUnit.Days => MaxDays,
            NoticeUnit.Weeks => MaxWeeks,
            NoticeUnit.Months => MaxMonths,
            _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unknown unit."),
        };
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, max);
        Value = value;
        Unit = unit;
    }

    public int Value { get; }

    public NoticeUnit Unit { get; }

    /// <summary>
    /// The last day a cancellation may arrive to end the contract with <paramref name="termEnd"/> (its last day):
    /// days and weeks are counted back from the end; months from the day after the end, then one day earlier
    /// (end 31 December, 3 months → 30 September; end 28 February, 1 month → 31 January). Where a month is too
    /// short the day moves to its last day and the result one day earlier, never later.
    /// </summary>
    public DateOnly LastDayToCancel(DateOnly termEnd) => Unit switch
    {
        NoticeUnit.Days => termEnd.AddDays(-Value),
        NoticeUnit.Weeks => termEnd.AddDays(-7 * Value),
        _ => termEnd.AddDays(1).AddMonths(-Value).AddDays(-1),
    };
}
