namespace NoMorePaper.Domain.Deadlines;

/// <summary>
/// What a deadline asks for (ADR-0028, F1). A fixed list: the settings per account, the recognition prompt
/// and contracts (M6) depend on it. Stored by name, so members may be added but never renamed.
/// </summary>
public enum DeadlineKind
{
    /// <summary>Pay an amount, e.g. an invoice; never for a direct debit.</summary>
    Payment,

    /// <summary>Last day to cancel a contract.</summary>
    Cancellation,

    /// <summary>An appointment, the only kind with a time of day; past from the following day on.</summary>
    Appointment,

    /// <summary>Something runs out, e.g. an identity card; past from the following day on.</summary>
    Expiry,

    /// <summary>Last day to object to a notice (appeal).</summary>
    Objection,

    /// <summary>Hand something in: papers, a form, an answer.</summary>
    Submission,

    /// <summary>Any other deadline.</summary>
    Other,
}
