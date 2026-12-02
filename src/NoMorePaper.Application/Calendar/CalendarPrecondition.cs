namespace NoMorePaper.Application.Calendar;

/// <summary>
/// When <see cref="ICalendarClient.PutAsync"/> may write: only a new event, only over a known version, or
/// always. A failed condition is <see cref="CalendarProblem.Conflict"/>; the sync then writes with
/// <see cref="Always"/>, since NoMorePaper leads (ADR-0012).
/// </summary>
public sealed record CalendarPrecondition
{
    private CalendarPrecondition(string? requiredETag, bool mustBeNew)
    {
        RequiredETag = requiredETag;
        MustBeNew = mustBeNew;
    }

    /// <summary>Only when no event is at the address yet (<c>If-None-Match: *</c>).</summary>
    public static CalendarPrecondition New { get; } = new(null, mustBeNew: true);

    /// <summary>Without a condition: overwrites whatever is there.</summary>
    public static CalendarPrecondition Always { get; } = new(null, mustBeNew: false);

    /// <summary>The version the event must still have (<c>If-Match</c>); <c>null</c> for <see cref="New"/> and <see cref="Always"/>.</summary>
    public string? RequiredETag { get; }

    public bool MustBeNew { get; }

    /// <summary>Only over the version <paramref name="etag"/> (<c>If-Match</c>), as the calendar sent it.</summary>
    public static CalendarPrecondition Matching(string etag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(etag);
        return new(etag, mustBeNew: false);
    }
}
