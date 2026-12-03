namespace NoMorePaper.Application.Calendar;

/// <summary>An account's connected iCloud calendar as stored (<c>calendar_connections</c>).</summary>
/// <param name="Calendar">Address of the calendar "NoMorePaper" found when connecting.</param>
/// <param name="Problem">Technical class of the last failure (e.g. <c>auth</c>, <c>network</c>); <c>null</c> after a good sync.</param>
/// <param name="LastSyncAt">The last sync that worked.</param>
/// <param name="LastFullSyncAt">The last sync that also compared the versions of all events with the calendar.</param>
/// <param name="Secret">Apple ID and app-specific password, encrypted (<see cref="CalendarSecrets"/>).</param>
/// <param name="UpdatedAt">Last change of the row; a pause after <see cref="CalendarSyncStatus.Throttled"/> counts from here.</param>
public sealed record CalendarConnection(
    Guid AccountId,
    Uri Calendar,
    CalendarSyncStatus Status,
    string? Problem,
    DateTimeOffset? LastSyncAt,
    DateTimeOffset? LastFullSyncAt,
    byte[] Secret,
    DateTimeOffset UpdatedAt)
{
    // The generated ToString would print the address and the encrypted secret.
    public override string ToString() => $"{nameof(CalendarConnection)} {AccountId} ({Status})";
}
