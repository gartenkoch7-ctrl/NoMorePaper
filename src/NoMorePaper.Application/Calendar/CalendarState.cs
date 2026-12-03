namespace NoMorePaper.Application.Calendar;

/// <summary>The signed-in account's connected calendar as the settings show it; never the Apple ID or password.</summary>
/// <param name="LastSyncAt">The last sync that went through (perhaps with skipped events); <c>null</c> before the first.</param>
/// <param name="EventCount">The events written into the calendar (one not yet written does not count).</param>
public sealed record CalendarState(CalendarSyncStatus Status, DateTimeOffset? LastSyncAt, int EventCount);
