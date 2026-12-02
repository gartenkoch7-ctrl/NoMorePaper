namespace NoMorePaper.Application.Calendar;

/// <summary>
/// An account's iCloud calendar over CalDAV (ADR-0012, ADR-0028). One-way: NoMorePaper writes and deletes its
/// own events in its own calendar "NoMorePaper" and reads only their versions. Every call signs in with the
/// given credentials; a failure is a <see cref="CalendarException"/> with its <see cref="CalendarProblem"/>.
/// </summary>
public interface ICalendarClient
{
    /// <summary>
    /// Signs in, finds the calendar named <see cref="CalendarName"/> or creates it (F11) and returns its address.
    /// Also the check of new credentials when an account connects.
    /// </summary>
    /// <exception cref="CalendarException"><see cref="CalendarProblem.Auth"/> for wrong credentials,
    /// <see cref="CalendarProblem.NoCalendar"/> when the calendar can neither be found nor created.</exception>
    Task<Uri> DiscoverAsync(CalendarCredentials credentials, CancellationToken cancellationToken);

    /// <summary>Writes the event into <paramref name="calendar"/> at an address made from its deadline.</summary>
    /// <returns>The address and the new version of the event.</returns>
    /// <exception cref="CalendarException"><see cref="CalendarProblem.Conflict"/> when <paramref name="precondition"/> failed.</exception>
    /// <exception cref="InvalidOperationException">The host cannot write events (e.g. its time zone is unknown); no request was sent.</exception>
    Task<RemoteCalendarEvent> PutAsync(
        CalendarCredentials credentials, Uri calendar, CalendarEvent calendarEvent, CalendarPrecondition precondition, CancellationToken cancellationToken);

    /// <summary>Deletes the event at <paramref name="eventAddress"/>; an event that is gone already counts as deleted.</summary>
    Task DeleteAsync(CalendarCredentials credentials, Uri eventAddress, CancellationToken cancellationToken);

    /// <summary>Every event in <paramref name="calendar"/> with its version, for the daily comparison.</summary>
    Task<IReadOnlyList<RemoteCalendarEvent>> ListEtagsAsync(CalendarCredentials credentials, Uri calendar, CancellationToken cancellationToken);

    /// <summary>Name of the own calendar in iCloud.</summary>
    public const string CalendarName = "NoMorePaper";
}
