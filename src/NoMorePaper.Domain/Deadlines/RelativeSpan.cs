namespace NoMorePaper.Domain.Deadlines;

/// <summary>
/// A deadline relative to the document date, e.g. "within 14 days" or "within one month" (ADR-0028, F6).
/// The LLM only reads it off the text; <see cref="DeadlineDate"/> does the arithmetic.
/// </summary>
public sealed record RelativeSpan
{
    /// <summary>Longest span accepted in days; longer ones are no deadline but noise.</summary>
    public const int MaxDays = 3660;

    /// <param name="amount">How many <paramref name="unit"/>s; at least 1, at most about ten years.</param>
    /// <exception cref="ArgumentOutOfRangeException">The amount or the unit is out of range.</exception>
    public RelativeSpan(int amount, RelativeUnit unit)
    {
        if (!Enum.IsDefined(unit))
        {
            throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unknown unit.");
        }

        var max = unit switch
        {
            RelativeUnit.Days => MaxDays,
            RelativeUnit.Weeks => MaxDays / 7,
            _ => MaxDays / 30,
        };
        ArgumentOutOfRangeException.ThrowIfLessThan(amount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amount, max);
        Amount = amount;
        Unit = unit;
    }

    public int Amount { get; }

    public RelativeUnit Unit { get; }

    /// <summary>The day the span ends when it starts on <paramref name="start"/>.</summary>
    public DateOnly From(DateOnly start) => Unit switch
    {
        RelativeUnit.Days => start.AddDays(Amount),
        RelativeUnit.Weeks => start.AddDays(Amount * 7),
        _ => start.AddMonths(Amount),
    };
}
