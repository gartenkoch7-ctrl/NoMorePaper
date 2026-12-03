using System.Collections.Concurrent;
using NoMorePaper.Application.Calendar;

namespace NoMorePaper.Server.Tests.Calendar;

/// <summary>
/// iCloud for the calendar endpoints: answers without a request, fails discover or delete with a chosen problem
/// and keeps the credentials it was given, so a test can say the password reached iCloud and nowhere else.
/// </summary>
internal sealed class FakeICloud : ICalendarClient
{
    public static readonly Uri Home = new("https://p01-caldav.icloud.com/123/calendars/nomorepaper/");

    public CalendarProblem? FailDiscover { get; set; }

    public CalendarProblem? FailDelete { get; set; }

    public CalendarCredentials? LastCredentials { get; private set; }

    public string EventFormat => "test";

    public Uri EventAddress(Uri calendar, Guid deadlineId) => new(calendar, $"{deadlineId:N}.ics");

    public Task<Uri> DiscoverAsync(CalendarCredentials credentials, CancellationToken cancellationToken)
    {
        LastCredentials = credentials;
        return FailDiscover is { } problem ? throw new CalendarException(problem, "discover failed") : Task.FromResult(Home);
    }

    public Task<RemoteCalendarEvent> PutAsync(
        CalendarCredentials credentials, Uri calendar, CalendarEvent calendarEvent, CalendarPrecondition precondition, CancellationToken cancellationToken) =>
        Task.FromResult(new RemoteCalendarEvent(EventAddress(calendar, calendarEvent.DeadlineId), "\"v1\""));

    /// <summary>The addresses of the events deleted, in order.</summary>
    public ConcurrentQueue<Uri> Deleted { get; } = new();

    public Task DeleteAsync(CalendarCredentials credentials, Uri eventAddress, CancellationToken cancellationToken)
    {
        if (FailDelete is { } problem)
        {
            throw new CalendarException(problem, "delete failed");
        }

        Deleted.Enqueue(eventAddress);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<RemoteCalendarEvent>> ListEtagsAsync(CalendarCredentials credentials, Uri calendar, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<RemoteCalendarEvent>>([]);
}
