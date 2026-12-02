namespace NoMorePaper.Contracts.Calendar;

/// <summary>The signed-in account's iCloud calendar (<c>GET /api/account/calendar</c>); never the Apple ID or password.</summary>
/// <param name="LastSyncAt">The last sync that worked; <c>null</c> when none did yet or nothing is connected.</param>
/// <param name="EventCount">How many deadlines are in the calendar.</param>
public sealed record CalendarConnectionDto(CalendarStatusDto Status, DateTimeOffset? LastSyncAt, int EventCount);
