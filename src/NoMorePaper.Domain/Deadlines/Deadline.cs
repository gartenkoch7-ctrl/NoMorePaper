using NoMorePaper.Domain.Documents;

namespace NoMorePaper.Domain.Deadlines;

/// <summary>
/// A deadline of a document: pay, cancel, an appointment, … (ADR-0028). It belongs to one document and is
/// visible to whoever sees the document; whoever may edit the document's fields may change it
/// (<see cref="Document.CanEdit"/>, checked by the caller). States: <c>Open → Done | Dismissed</c> and back to
/// <c>Open</c>. Whether it is past or overdue is computed from the day (<see cref="IsPast"/>, <see cref="IsOverdue"/>).
/// </summary>
public sealed class Deadline
{
    /// <summary>Longest description kept ("what to do"), a short German phrase.</summary>
    public const int MaxWhatLength = 80;

    // For EF Core; every other path goes through Recognize or CreateManual.
    private Deadline()
    {
    }

    /// <summary>Version 7 GUID; also the calendar event's UID (<c>&lt;id&gt;@nomorepaper</c>).</summary>
    public Guid Id { get; private set; }

    public Guid DocumentId { get; private set; }

    public DeadlineKind Kind { get; private set; }

    /// <summary>The day it is due.</summary>
    public DateOnly DueDate { get; private set; }

    /// <summary>Time of day, local time; only for <see cref="DeadlineKind.Appointment"/>.</summary>
    public TimeOnly? DueTime { get; private set; }

    /// <summary>What is to be done, at most <see cref="MaxWhatLength"/> characters; <c>null</c> when nothing is said.</summary>
    public string? What { get; private set; }

    /// <summary>The amount to pay, as recognized; shown in the app only, never in the calendar.</summary>
    public Money? Amount { get; private set; }

    public DeadlineState State { get; private set; }

    public DeadlineSource Source { get; private set; }

    /// <summary>When somebody confirmed or changed it, in UTC; <c>null</c> while nobody did.</summary>
    public DateTimeOffset? ConfirmedAt { get; private set; }

    /// <summary>When it was checked off, in UTC; <c>null</c> unless <see cref="DeadlineState.Done"/>.</summary>
    public DateTimeOffset? DoneAt { get; private set; }

    /// <summary>Who checked it off; <c>null</c> unless <see cref="DeadlineState.Done"/>.</summary>
    public Guid? DoneBy { get; private set; }

    /// <summary>Last change of any kind, in UTC.</summary>
    public DateTimeOffset ChangedAt { get; private set; }

    /// <summary>
    /// The kind it was recognized with, kept when an editor first changed kind or date; <c>null</c> while neither
    /// changed and for a deadline added by hand (together with <see cref="OriginalDue"/>).
    /// </summary>
    public DeadlineKind? OriginalKind { get; private set; }

    /// <summary>The day it was recognized with, kept with <see cref="OriginalKind"/>.</summary>
    public DateOnly? OriginalDue { get; private set; }

    /// <summary>Recognized by the local LLM and nobody confirmed it yet: shown as "recognized automatically".</summary>
    public bool IsAutomatic => Source == DeadlineSource.Recognized && ConfirmedAt is null;

    /// <summary>
    /// Whether a recognition that finds <paramref name="kind"/> on <paramref name="dueDate"/> means this deadline:
    /// its kind and day now, or those it was recognized with before an editor changed them (<see cref="OriginalKind"/>).
    /// Such a finding is not added again.
    /// </summary>
    public bool Matches(DeadlineKind kind, DateOnly dueDate) =>
        (Kind == kind && DueDate == dueDate) || (OriginalKind == kind && OriginalDue == dueDate);

    /// <summary>A deadline found by the local LLM; it counts at once but stays <see cref="IsAutomatic"/>.</summary>
    /// <exception cref="ArgumentException">A value is invalid, or a time is given for a kind other than an appointment.</exception>
    public static Deadline Recognize(
        Guid documentId, DeadlineKind kind, DateOnly dueDate, TimeOnly? dueTime, string? what, Money? amount, DateTimeOffset at) =>
        Create(documentId, kind, dueDate, dueTime, what, amount, DeadlineSource.Recognized, at);

    /// <summary>A deadline added by hand by somebody who may edit the document.</summary>
    /// <exception cref="ArgumentException">A value is invalid, or a time is given for a kind other than an appointment.</exception>
    public static Deadline CreateManual(
        Guid documentId, DeadlineKind kind, DateOnly dueDate, TimeOnly? dueTime, string? what, DateTimeOffset at) =>
        Create(documentId, kind, dueDate, dueTime, what, amount: null, DeadlineSource.Manual, at);

    /// <summary>Confirms it as it is; a confirmed deadline is no longer replaced by a new recognition.</summary>
    /// <exception cref="InvalidOperationException">It is not open.</exception>
    public void Confirm(DateTimeOffset at)
    {
        RequireState(nameof(Confirm), DeadlineState.Open);
        ConfirmedAt ??= at.ToUniversalTime();
        Touch(at);
    }

    /// <summary>Throws it away as wrongly recognized; the same kind and date are not recognized again.</summary>
    /// <exception cref="InvalidOperationException">It is not open.</exception>
    public void Dismiss(DateTimeOffset at)
    {
        RequireState(nameof(Dismiss), DeadlineState.Open);
        State = DeadlineState.Dismissed;
        Touch(at);
    }

    /// <summary>Checks it off; its calendar event goes away.</summary>
    /// <exception cref="InvalidOperationException">It is not open.</exception>
    public void MarkDone(Guid actor, DateTimeOffset at)
    {
        if (actor == Guid.Empty)
        {
            throw new ArgumentException("Somebody checks it off.", nameof(actor));
        }

        RequireState(nameof(MarkDone), DeadlineState.Open);
        State = DeadlineState.Done;
        DoneAt = at.ToUniversalTime();
        DoneBy = actor;
        Touch(at);
    }

    /// <summary>Opens a done or dismissed deadline again.</summary>
    /// <exception cref="InvalidOperationException">It is open already.</exception>
    public void Reopen(DateTimeOffset at)
    {
        RequireState(nameof(Reopen), DeadlineState.Done, DeadlineState.Dismissed);
        State = DeadlineState.Open;
        DoneAt = null;
        DoneBy = null;
        Touch(at);
    }

    /// <summary>
    /// Sets kind, date, time and description as an editor chose them, in any state; it then counts as confirmed.
    /// The amount stays as recognized. The first change of a recognized kind or date keeps what was recognized
    /// (<see cref="Matches"/>), so a new recognition of the same text does not add it a second time.
    /// </summary>
    /// <exception cref="ArgumentException">A value is invalid, or a time is given for a kind other than an appointment.</exception>
    public void Change(DeadlineKind kind, DateOnly dueDate, TimeOnly? dueTime, string? what, DateTimeOffset at)
    {
        var description = Validate(kind, dueTime, what);
        if (Source == DeadlineSource.Recognized && OriginalKind is null && (kind != Kind || dueDate != DueDate))
        {
            OriginalKind = Kind;
            OriginalDue = DueDate;
        }

        Kind = kind;
        DueDate = dueDate;
        DueTime = dueTime;
        What = description;
        ConfirmedAt ??= at.ToUniversalTime();
        Touch(at);
    }

    /// <summary>
    /// Whether it is over by itself: an appointment or an expiry from the day after its date on (ADR-0028, F5).
    /// Other kinds are never past; they become overdue instead.
    /// </summary>
    public bool IsPast(DateOnly today) => PassesByItself(Kind) && DueDate < today;

    /// <summary>Whether it is open, its day has gone by, and it does not pass by itself (<see cref="IsPast"/>).</summary>
    public bool IsOverdue(DateOnly today) => State == DeadlineState.Open && !PassesByItself(Kind) && DueDate < today;

    private static bool PassesByItself(DeadlineKind kind) => kind is DeadlineKind.Appointment or DeadlineKind.Expiry;

    private static Deadline Create(
        Guid documentId, DeadlineKind kind, DateOnly dueDate, TimeOnly? dueTime, string? what, Money? amount, DeadlineSource source, DateTimeOffset at)
    {
        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("A deadline belongs to a document.", nameof(documentId));
        }

        var description = Validate(kind, dueTime, what);
        var utc = at.ToUniversalTime();
        return new Deadline
        {
            Id = Guid.CreateVersion7(utc),
            DocumentId = documentId,
            Kind = kind,
            DueDate = dueDate,
            DueTime = dueTime,
            What = description,
            Amount = amount,
            State = DeadlineState.Open,
            Source = source,
            ChangedAt = utc,
        };
    }

    // Returns the description to keep: trimmed, null when blank.
    private static string? Validate(DeadlineKind kind, TimeOnly? dueTime, string? what)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind.");
        }

        if (dueTime is not null && kind != DeadlineKind.Appointment)
        {
            throw new ArgumentException("Only an appointment has a time of day.", nameof(dueTime));
        }

        var description = string.IsNullOrWhiteSpace(what) ? null : what.Trim();
        if (description is { Length: > MaxWhatLength })
        {
            throw new ArgumentException($"At most {MaxWhatLength} characters.", nameof(what));
        }

        return description;
    }

    private void RequireState(string operation, params DeadlineState[] allowed)
    {
        if (!allowed.Contains(State))
        {
            throw new InvalidOperationException($"{operation} is not allowed for deadline {Id} in state {State}.");
        }
    }

    private void Touch(DateTimeOffset at) => ChangedAt = at.ToUniversalTime();
}
