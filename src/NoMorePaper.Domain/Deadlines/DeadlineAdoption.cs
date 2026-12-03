namespace NoMorePaper.Domain.Deadlines;

/// <summary>
/// Whether deadlines of a kind go into an account's calendar and Home Assistant reminders (ADR-0012). It does
/// not hide anything: the deadlines page lists every deadline (ADR-0028, F2).
/// </summary>
public enum DeadlineAdoption
{
    /// <summary>As soon as it is recognized.</summary>
    Automatic,

    /// <summary>Once somebody confirmed or changed it, or added it by hand; the factory setting.</summary>
    AfterConfirmation,

    /// <summary>Never.</summary>
    Never,
}
