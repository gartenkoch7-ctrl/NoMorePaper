using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Calendar;

/// <summary>
/// Connections and written events of the accounts' iCloud calendars (ADR-0012, ADR-0028), and what the sync
/// should write: the open deadlines of the documents an account sees.
/// </summary>
public interface ICalendarStore
{
    /// <summary>Every account with a connected calendar, whatever its status.</summary>
    Task<IReadOnlyList<Guid>> ConnectedAccountsAsync(CancellationToken cancellationToken);

    /// <returns>The account's connection, or <c>null</c> when none is connected.</returns>
    Task<CalendarConnection?> GetAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>
    /// Connects or reconnects the account's calendar with status <see cref="CalendarSyncStatus.Ok"/>. The same
    /// calendar keeps its events and times (on another host of iCloud, same path: its events, at their addresses
    /// there); another one starts without events (those stay in the old calendar).
    /// </summary>
    Task ConnectAsync(Guid accountId, Uri calendar, byte[] secret, DateTimeOffset at, CancellationToken cancellationToken);

    /// <summary>
    /// Leaves the outcome of a sync run on the connection, but only while it is still <paramref name="basis"/>
    /// (same calendar and credentials): a run must not overwrite a reconnect that happened meanwhile.
    /// </summary>
    /// <returns><c>false</c> when the connection is gone or was changed meanwhile; nothing was stored.</returns>
    Task<bool> RecordAsync(CalendarConnection basis, CalendarSyncRecord record, CancellationToken cancellationToken);

    /// <summary>
    /// The calendar was found at another address: the events of the old one are forgotten. Only while the
    /// connection is still <paramref name="basis"/>, as with <see cref="RecordAsync"/>.
    /// </summary>
    /// <param name="keepEvents">The same calendar on another host: its events are kept, every address moved to the
    /// host of <paramref name="calendar"/> (the paths stay).</param>
    /// <returns><c>false</c> when the connection is gone or was changed meanwhile; nothing was changed.</returns>
    Task<bool> MoveCalendarAsync(CalendarConnection basis, Uri calendar, bool keepEvents, DateTimeOffset at, CancellationToken cancellationToken);

    /// <summary>Removes the connection and with it the remembered events.</summary>
    /// <returns><c>false</c> when nothing was connected.</returns>
    Task<bool> DisconnectAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>
    /// Removes the connection read as <paramref name="basis"/> (same credentials; the sync may have moved the
    /// calendar meanwhile), but only while every remembered event is one of <paramref name="remaining"/> (those that
    /// could not be taken out of the calendar), or <paramref name="anyway"/>. A sync that remembers an event
    /// afterwards waits for this and then finds the account disconnected, so it takes its event out itself.
    /// </summary>
    /// <returns>The other remembered events (a sync wrote them meanwhile); the connection is gone when there are none
    /// or <paramref name="anyway"/>, otherwise nothing was changed. <c>null</c> when the connection is gone already or
    /// was replaced by a new connect; nothing was changed.</returns>
    Task<IReadOnlyList<SyncedCalendarEvent>?> DisconnectIfOnlyAsync(
        CalendarConnection basis, IReadOnlyCollection<SyncedCalendarEvent> remaining, bool anyway, CancellationToken cancellationToken);

    /// <summary>The events written into the account's calendar.</summary>
    Task<IReadOnlyList<SyncedCalendarEvent>> EventsAsync(Guid accountId, CancellationToken cancellationToken);

    Task<int> CountEventsAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>
    /// Remembers a written event, replacing the one of the same deadline, but only while the account is still
    /// connected to the calendar of <paramref name="basis"/>.
    /// </summary>
    /// <returns><c>false</c> when the account disconnected or connected another calendar meanwhile; nothing was stored.</returns>
    Task<bool> SaveEventAsync(CalendarConnection basis, SyncedCalendarEvent calendarEvent, DateTimeOffset at, CancellationToken cancellationToken);

    Task RemoveEventAsync(Guid accountId, Guid deadlineId, CancellationToken cancellationToken);

    /// <summary>
    /// Forgets the event, but only while it is still remembered as <paramref name="calendarEvent"/> (version and
    /// content): one a sync wrote again meanwhile stays, so it can be taken out too.
    /// </summary>
    /// <returns><c>false</c> when it was no longer remembered so; nothing was forgotten.</returns>
    Task<bool> ForgetEventAsync(Guid accountId, SyncedCalendarEvent calendarEvent, CancellationToken cancellationToken);

    /// <summary>
    /// The open deadlines of the documents the account sees: shared ones and its own private ones, never another
    /// account's private ones, never one in the trash.
    /// </summary>
    Task<IReadOnlyList<CalendarCandidate>> CandidatesAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>The account's own settings per kind; the rest have the factory setting (<see cref="DeadlineDefaults.Complete"/>).</summary>
    Task<IReadOnlyList<DeadlineKindSetting>> KindSettingsAsync(Guid accountId, CancellationToken cancellationToken);
}
