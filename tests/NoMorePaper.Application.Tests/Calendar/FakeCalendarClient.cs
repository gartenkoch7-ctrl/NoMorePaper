using NoMorePaper.Application.Calendar;

namespace NoMorePaper.Application.Tests.Calendar;

/// <summary>
/// A calendar in memory that keeps the conditions of CalDAV: a new event only where none is, a write over a version
/// only while it is unchanged (else <see cref="CalendarProblem.Conflict"/>). Failures are set per operation.
/// </summary>
internal sealed class FakeCalendarClient : ICalendarClient
{
    public static readonly Uri Home = new("https://p01-caldav.icloud.com/123/calendars/nomorepaper/");

    private int _version;

    /// <summary>The events in the calendar by address, with their version.</summary>
    public Dictionary<Uri, string> Events { get; } = [];

    /// <summary>The events as last written, by deadline.</summary>
    public Dictionary<Guid, CalendarEvent> Written { get; } = [];

    /// <summary>Every request as <c>discover</c>, <c>report</c>, <c>put new|match|always &lt;id&gt;</c> or <c>delete &lt;id&gt;</c>.</summary>
    public List<string> Calls { get; } = [];

    public CalendarCredentials? LastCredentials { get; private set; }

    public Uri Found { get; set; } = Home;

    public CalendarProblem? FailDiscover { get; set; }

    /// <summary>Runs while the calendar is searched, e.g. to reconnect meanwhile.</summary>
    public Action? OnDiscover { get; set; }

    /// <summary>Runs when an event is written, before the calendar answers.</summary>
    public Action? OnPut { get; set; }

    public CalendarProblem? FailReport { get; set; }

    public CalendarProblem? FailPut { get; set; }

    public CalendarProblem? FailDelete { get; set; }

    /// <summary>Deadlines whose event the calendar does not take (write or delete), with the problem it answers.</summary>
    public Dictionary<Guid, CalendarProblem> FailFor { get; } = [];

    /// <summary>The host cannot write events (unknown time zone): <see cref="InvalidOperationException"/> before any request.</summary>
    public bool HostCannotWrite { get; set; }

    /// <summary>What a write over a version answers when the event is gone: 412, or 404 as some servers do.</summary>
    public CalendarProblem MatchOnMissing { get; set; } = CalendarProblem.Conflict;

    public static Uri AddressOf(Guid deadlineId, Uri? calendar = null) => new(calendar ?? Home, $"{deadlineId:D}.ics");

    public string EventFormat { get; set; } = "";

    public Uri EventAddress(Uri calendar, Guid deadlineId) => AddressOf(deadlineId, calendar);

    public Task<Uri> DiscoverAsync(CalendarCredentials credentials, CancellationToken cancellationToken)
    {
        LastCredentials = credentials;
        Calls.Add("discover");
        OnDiscover?.Invoke();
        return FailDiscover is { } problem ? throw new CalendarException(problem, "discover failed") : Task.FromResult(Found);
    }

    public Task<RemoteCalendarEvent> PutAsync(
        CalendarCredentials credentials, Uri calendar, CalendarEvent calendarEvent, CalendarPrecondition precondition, CancellationToken cancellationToken)
    {
        LastCredentials = credentials;
        if (HostCannotWrite)
        {
            throw new InvalidOperationException("Time zone unknown.", new TimeZoneNotFoundException());
        }

        var kind = precondition.MustBeNew ? "new" : precondition.RequiredETag is null ? "always" : "match";
        Calls.Add($"put {kind} {calendarEvent.DeadlineId}");
        OnPut?.Invoke();
        if (FailFor.TryGetValue(calendarEvent.DeadlineId, out var refused))
        {
            throw new CalendarException(refused, "put of this event failed");
        }

        if (FailPut is { } problem)
        {
            throw new CalendarException(problem, "put failed");
        }

        var address = AddressOf(calendarEvent.DeadlineId, calendar);
        var exists = Events.TryGetValue(address, out var current);
        if (precondition.RequiredETag is not null && !exists)
        {
            throw new CalendarException(MatchOnMissing, "precondition failed");
        }

        if ((precondition.MustBeNew && exists) || (precondition.RequiredETag is { } etag && current != etag))
        {
            throw new CalendarException(CalendarProblem.Conflict, "precondition failed");
        }

        var version = $"\"v{++_version}\"";
        Events[address] = version;
        Written[calendarEvent.DeadlineId] = calendarEvent;
        return Task.FromResult(new RemoteCalendarEvent(address, version));
    }

    public Task DeleteAsync(CalendarCredentials credentials, Uri eventAddress, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        LastCredentials = credentials;
        var id = Path.GetFileNameWithoutExtension(eventAddress.AbsolutePath);
        Calls.Add($"delete {id}");
        if (FailFor.TryGetValue(Guid.Parse(id), out var refused))
        {
            throw new CalendarException(refused, "delete of this event failed");
        }

        if (FailDelete is { } problem)
        {
            throw new CalendarException(problem, "delete failed");
        }

        Events.Remove(eventAddress);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<RemoteCalendarEvent>> ListEtagsAsync(CalendarCredentials credentials, Uri calendar, CancellationToken cancellationToken)
    {
        LastCredentials = credentials;
        Calls.Add("report");
        if (FailReport is { } problem)
        {
            throw new CalendarException(problem, "report failed");
        }

        return Task.FromResult<IReadOnlyList<RemoteCalendarEvent>>([.. Events.Select(entry => new RemoteCalendarEvent(entry.Key, entry.Value))]);
    }
}
