namespace NoMorePaper.Domain.Deadlines;

/// <summary>
/// How an account handles deadlines of one kind (ADR-0028, F3): whether they go into its calendar and
/// reminders (<see cref="Adoption"/>) and how many days ahead it is reminded (<see cref="LeadDays"/>).
/// </summary>
public sealed record DeadlineKindSetting
{
    /// <summary>Most days of lead time.</summary>
    public const int MaxLeadDays = 90;

    /// <exception cref="ArgumentOutOfRangeException">A value is out of range.</exception>
    public DeadlineKindSetting(DeadlineKind kind, DeadlineAdoption adoption, int leadDays)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind.");
        }

        if (!Enum.IsDefined(adoption))
        {
            throw new ArgumentOutOfRangeException(nameof(adoption), adoption, "Unknown adoption.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(leadDays);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(leadDays, MaxLeadDays);
        Kind = kind;
        Adoption = adoption;
        LeadDays = leadDays;
    }

    public DeadlineKind Kind { get; }

    public DeadlineAdoption Adoption { get; }

    /// <summary>Days between the reminder and the due date; 0 reminds on the day itself.</summary>
    public int LeadDays { get; }
}
