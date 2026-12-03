namespace NoMorePaper.Domain.Supply;

/// <summary>
/// A meter value on a day (ADR-0029), in the meter's unit. A meter keeps one value per day: a value of the same or
/// a stronger source replaces it, a weaker one does not (<see cref="ReadingPriority"/>, <see cref="Analysis.ReadingConflict"/>).
/// It always keeps its <see cref="Source"/>. A value read from a bill counts at once but stays <see cref="NeedsReview"/>
/// until somebody confirms it; so does any value that differs much from another source's value of the same day.
/// </summary>
public sealed class Reading
{
    /// <summary>Most decimal places kept (stored as <c>numeric(12, 3)</c>).</summary>
    public const int MaxDecimalPlaces = 3;

    /// <summary>Largest value that fits the stored precision.</summary>
    public const decimal MaxValue = 999_999_999.999m;

    // For EF Core; every other path goes through Record.
    private Reading()
    {
    }

    /// <summary>Version 7 GUID.</summary>
    public Guid Id { get; private set; }

    public Guid MeterId { get; private set; }

    /// <summary>The day the meter showed <see cref="Value"/>; one reading per meter and day.</summary>
    public DateOnly Day { get; private set; }

    /// <summary>The meter value, at least 0, at most <see cref="MaxDecimalPlaces"/> decimal places.</summary>
    public decimal Value { get; private set; }

    public ReadingSource Source { get; private set; }

    /// <summary>Read from a bill, or it differs much from another source's value; shown as "to be checked".</summary>
    public bool NeedsReview { get; private set; }

    /// <summary>
    /// The bill (or stored meter photo) it was read from; <c>null</c> for a value by hand or from Home Assistant, and
    /// once that document was deleted for good (the value stays, so a stored bill value may have none).
    /// </summary>
    public Guid? DocumentId { get; private set; }

    /// <summary>When the current value was recorded, in UTC.</summary>
    public DateTimeOffset RecordedAt { get; private set; }

    /// <summary>A new meter value; one from a bill needs review.</summary>
    /// <exception cref="ArgumentException">A value is invalid, or a document is missing for a bill or given for a value by hand or from Home Assistant.</exception>
    public static Reading Record(Guid meterId, DateOnly day, decimal value, ReadingSource source, Guid? documentId, DateTimeOffset at)
    {
        if (meterId == Guid.Empty)
        {
            throw new ArgumentException("A reading belongs to a meter.", nameof(meterId));
        }

        Validate(value, source, documentId);
        var utc = at.ToUniversalTime();
        return new Reading
        {
            Id = Guid.CreateVersion7(utc),
            MeterId = meterId,
            Day = day,
            Value = value,
            Source = source,
            NeedsReview = source == ReadingSource.Invoice,
            DocumentId = documentId,
            RecordedAt = utc,
        };
    }

    /// <summary>
    /// Takes the value of the same day from <paramref name="source"/>, as <see cref="Analysis.ReadingConflict"/> decided;
    /// it needs review again when it comes from a bill or when the decision found a conflict.
    /// </summary>
    /// <param name="conflict">The decision's <see cref="Analysis.ReadingDecision.Conflict"/>; taken here so it cannot get lost.</param>
    /// <exception cref="ArgumentException">A value is invalid, or a document does not fit the source.</exception>
    /// <exception cref="InvalidOperationException">The source is weaker than the current one (<see cref="ReadingPriority"/>).</exception>
    public void Replace(decimal value, ReadingSource source, Guid? documentId, bool conflict, DateTimeOffset at)
    {
        Validate(value, source, documentId);
        if (!ReadingPriority.Replaces(source, Source))
        {
            throw new InvalidOperationException($"A value from {source} does not replace one from {Source}.");
        }

        Value = value;
        Source = source;
        DocumentId = documentId;
        NeedsReview = conflict || source == ReadingSource.Invoice;
        RecordedAt = at.ToUniversalTime();
    }

    /// <summary>Somebody checked the value; it no longer needs review.</summary>
    public void Confirm() => NeedsReview = false;

    /// <summary>Marks it "to be checked", e.g. because another source showed a much different value that day.</summary>
    public void MarkForReview() => NeedsReview = true;

    private static void Validate(decimal value, ReadingSource source, Guid? documentId)
    {
        if (value < 0m || value > MaxValue || decimal.Round(value, MaxDecimalPlaces) != value)
        {
            throw new ArgumentException($"From 0 to {MaxValue}, at most {MaxDecimalPlaces} decimal places.", nameof(value));
        }

        _ = ReadingPriority.Rank(source);
        var fits = source switch
        {
            ReadingSource.Invoice => documentId is not null && documentId != Guid.Empty,
            ReadingSource.Photo => documentId != Guid.Empty,
            _ => documentId is null,
        };
        if (!fits)
        {
            throw new ArgumentException($"A document is required for a bill, optional for a photo and not allowed for {source}.", nameof(documentId));
        }
    }
}
