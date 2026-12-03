namespace NoMorePaper.Domain.Deadlines;

/// <summary>
/// The title of a calendar event and a Home Assistant reminder (ADR-0028, F9): "kind: correspondent", e.g.
/// "Kündigung: Kfz-Versicherung"; only the kind when the document has no correspondent. Never an amount or a
/// description: the title leaves the household's network (ADR-0012).
/// </summary>
public static class DeadlineTitle
{
    /// <summary>The title for a deadline of <paramref name="kind"/> from <paramref name="correspondent"/>.</summary>
    /// <param name="correspondent">Name of the document's correspondent; <c>null</c> or blank when it has none.</param>
    /// <exception cref="ArgumentOutOfRangeException">The kind is unknown.</exception>
    public static string For(DeadlineKind kind, string? correspondent)
    {
        var name = KindName(kind);
        return string.IsNullOrWhiteSpace(correspondent) ? name : $"{name}: {correspondent.Trim()}";
    }

    /// <summary>The German name of the kind as the household reads it in calendar and reminders.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The kind is unknown.</exception>
    public static string KindName(DeadlineKind kind) => kind switch
    {
        DeadlineKind.Payment => "Zahlung",
        DeadlineKind.Cancellation => "Kündigung",
        DeadlineKind.Appointment => "Termin",
        DeadlineKind.Expiry => "Ablauf",
        DeadlineKind.Objection => "Widerspruch",
        DeadlineKind.Submission => "Einreichen",
        DeadlineKind.Other => "Sonstige",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind."),
    };
}
