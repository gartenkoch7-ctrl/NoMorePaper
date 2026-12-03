namespace NoMorePaper.Application.Calendar;

/// <summary>An event as the calendar holds it: its address and its version.</summary>
/// <param name="Href">Absolute address of the event.</param>
/// <param name="ETag">The calendar's version of the event, as sent (quotes included); <c>null</c> when it did not tell.</param>
public sealed record RemoteCalendarEvent(Uri Href, string? ETag);
