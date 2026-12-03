namespace NoMorePaper.Infrastructure.Calendar;

/// <summary>
/// A row of <c>calendar_events</c>: a deadline written into an account's calendar. It outlives its deadline on
/// purpose, so the sync can still delete the event after the deadline or its document is gone.
/// </summary>
internal sealed class CalendarEventRow
{
    public Guid AccountId { get; set; }

    public Guid DeadlineId { get; set; }

    /// <summary>Address of the event in the calendar.</summary>
    public string Href { get; set; } = "";

    /// <summary>The server's version of the event; <c>null</c> when the server did not tell.</summary>
    public string? ETag { get; set; }

    /// <summary>SHA-256 of the written event as hex digits; the event is written again only when it changes.</summary>
    public string ContentHash { get; set; } = "";

    public DateTimeOffset SyncedAt { get; set; }
}
