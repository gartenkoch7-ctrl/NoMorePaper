namespace NoMorePaper.Domain.Deadlines;

/// <summary>
/// Factory settings per kind (ADR-0028, F1): every kind after confirmation (ADR-0012), lead times payment 3,
/// cancellation 14, appointment 1, expiry 30, objection 7, submission 7, other 3 days. An account stores only
/// what it changed.
/// </summary>
public static class DeadlineDefaults
{
    /// <summary>The factory setting of <paramref name="kind"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The kind is unknown.</exception>
    public static DeadlineKindSetting For(DeadlineKind kind) =>
        new(kind, DeadlineAdoption.AfterConfirmation, LeadDays(kind));

    /// <summary>One setting per kind, in the order of <see cref="DeadlineKind"/>: the stored ones, the factory setting for the rest.</summary>
    /// <param name="stored">An account's own settings; a later one of the same kind wins.</param>
    public static IReadOnlyList<DeadlineKindSetting> Complete(IEnumerable<DeadlineKindSetting> stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        var own = new Dictionary<DeadlineKind, DeadlineKindSetting>();
        foreach (var setting in stored)
        {
            own[setting.Kind] = setting;
        }

        return Enum.GetValues<DeadlineKind>().Select(kind => own.GetValueOrDefault(kind) ?? For(kind)).ToList().AsReadOnly();
    }

    private static int LeadDays(DeadlineKind kind) => kind switch
    {
        DeadlineKind.Payment => 3,
        DeadlineKind.Cancellation => 14,
        DeadlineKind.Appointment => 1,
        DeadlineKind.Expiry => 30,
        DeadlineKind.Objection => 7,
        DeadlineKind.Submission => 7,
        DeadlineKind.Other => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind."),
    };
}
