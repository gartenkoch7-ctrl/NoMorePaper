namespace NoMorePaper.Application.Calendar;

/// <summary>A deadline written into an account's calendar, as the sync remembers it (<c>calendar_events</c>).</summary>
/// <param name="Href">Address of the event in the calendar.</param>
/// <param name="ETag">The calendar's version after the write; <c>null</c> when it did not tell.</param>
/// <param name="ContentHash">What was written (<see cref="CalendarEventHash"/>); the event is written again only when it changes.</param>
public sealed record SyncedCalendarEvent(Guid DeadlineId, Uri Href, string? ETag, string ContentHash);
