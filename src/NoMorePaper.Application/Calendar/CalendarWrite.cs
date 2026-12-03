namespace NoMorePaper.Application.Calendar;

/// <summary>One event a sync writes (<see cref="CalendarSyncPlan"/>).</summary>
/// <param name="ContentHash">The event's <see cref="CalendarEventHash"/>, remembered after the write.</param>
/// <param name="Precondition">When the calendar may take it; a failed one is retried with <see cref="CalendarPrecondition.Always"/>.</param>
public sealed record CalendarWrite(CalendarEvent Event, string ContentHash, CalendarPrecondition Precondition);
