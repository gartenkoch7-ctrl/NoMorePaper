namespace NoMorePaper.Domain.Contracts;

/// <summary>
/// The running time of a contract: from <see cref="Start"/> a first term of <see cref="InitialMonths"/>, then renewed
/// by <see cref="RenewalMonths"/> each time. A renewal of 0 means it runs on without fixed ends after the first term
/// (cancellable any time with notice), as German consumer contracts have to since March 2022.
/// </summary>
public sealed record ContractTerm
{
    /// <summary>Longest first term or renewal accepted: ten years.</summary>
    public const int MaxMonths = 120;

    /// <summary>Earliest year of a start accepted; earlier is a misread date.</summary>
    public const int FirstYear = 1900;

    /// <summary>Latest year of a start accepted; later is a misread date.</summary>
    public const int LastYear = 2200;

    // Monthly renewals over the whole accepted year range; only guards against a loop without end.
    private const int MaxTerms = (LastYear - FirstYear + 2) * 12;

    /// <param name="start">First day of the contract.</param>
    /// <param name="initialMonths">First term in months; 0 when there is none.</param>
    /// <param name="renewalMonths">Each renewal in months; 0 when it runs on without fixed ends.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The start is outside <see cref="FirstYear"/> to <see cref="LastYear"/>, or a number of months is negative or above <see cref="MaxMonths"/>.
    /// </exception>
    public ContractTerm(DateOnly start, int initialMonths, int renewalMonths)
    {
        if (start.Year is < FirstYear or > LastYear)
        {
            throw new ArgumentOutOfRangeException(nameof(start), start, $"From {FirstYear} to {LastYear}.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(initialMonths);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(initialMonths, MaxMonths);
        ArgumentOutOfRangeException.ThrowIfNegative(renewalMonths);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(renewalMonths, MaxMonths);
        Start = start;
        InitialMonths = initialMonths;
        RenewalMonths = renewalMonths;
    }

    public DateOnly Start { get; }

    public int InitialMonths { get; }

    public int RenewalMonths { get; }

    /// <summary>
    /// The first chance to cancel whose last day is <paramref name="today"/> or later: the end of the first term
    /// or of a renewal, and the last day the cancellation has to arrive.
    /// </summary>
    /// <returns><c>null</c> when there is no fixed end any more: it runs on and can be cancelled any time with notice.</returns>
    public CancellationWindow? NextCancellation(NoticePeriod notice, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(notice);

        // Without a first term the first end is after the first renewal.
        var months = InitialMonths > 0 ? InitialMonths : RenewalMonths;
        var termStart = Start;
        for (var term = 0; months > 0 && term < MaxTerms; term++)
        {
            var end = TermEnd(termStart, months);
            var lastDay = notice.LastDayToCancel(end);
            if (lastDay >= today)
            {
                return new CancellationWindow(lastDay, end);
            }

            // The year bound keeps the next renewal inside the calendar.
            if (RenewalMonths == 0 || end.Year > LastYear)
            {
                return null;
            }

            // Each renewal counts from the end of the one before (BGB §190), not from the start: a clamped month end
            // (start on the 31st, a term ending in February) must not pull the later ends forward.
            termStart = end.AddDays(1);
            months = RenewalMonths;
        }

        return null;
    }

    /// <summary>The last day of the first <paramref name="months"/> from <see cref="Start"/>, see <see cref="TermEnd"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The number of months is below 1.</exception>
    public DateOnly EndAfter(int months) => TermEnd(Start, months);

    /// <summary>
    /// The last day of a span of <paramref name="months"/> from <paramref name="from"/> (BGB §188): the day before the
    /// same day of the month, or the last day of the month when that day does not exist (start 31 January, one
    /// month → 28 February; start 1 March 2027, a year → 29 February 2028).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The number of months is below 1.</exception>
    public static DateOnly TermEnd(DateOnly from, int months)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(months, 1);
        var target = from.AddMonths(months);
        return target.Day < from.Day ? target : target.AddDays(-1);
    }
}
