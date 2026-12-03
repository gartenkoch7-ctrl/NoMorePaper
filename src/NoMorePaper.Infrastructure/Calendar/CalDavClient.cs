using System.Net;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Calendar;

namespace NoMorePaper.Infrastructure.Calendar;

/// <summary>
/// <see cref="ICalendarClient"/> over CalDAV with <see cref="HttpClient"/> and <c>System.Xml</c> (ADR-0028, F10):
/// basic authentication with an app-specific password, discovery from the root through
/// <c>current-user-principal</c> and <c>calendar-home-set</c> (RFC 5397, RFC 4791), events as
/// <see cref="IcsWriter"/> text at <c>&lt;deadlineId&gt;.ics</c>.
/// </summary>
/// <remarks>
/// Owns its <see cref="HttpClient"/>, which must not follow redirects itself (it would drop the sign-in) and
/// whose own time limit is off: each request sets <see cref="CalDavSettings.Timeout"/>.
/// </remarks>
public sealed partial class CalDavClient : ICalendarClient, IDisposable
{
    private const string XmlType = "application/xml";
    private const string CalendarType = "text/calendar";

    private readonly HttpClient _http;
    private readonly CalDavSettings _settings;
    private readonly TimeProvider _time;
    private readonly ILogger<CalDavClient> _logger;

    /// <summary>Parent domain of the root's host (<c>icloud.com</c>); its other hosts may hold the calendars.</summary>
    private readonly string _trustedDomain;

    /// <summary>Only writing needs the zone; an unknown one fails every write, never connecting or deleting.</summary>
    private readonly Lazy<TimeZoneInfo> _zone;

    public CalDavClient(HttpClient http, CalDavSettings settings, TimeProvider time, ILogger<CalDavClient> logger)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(logger);
        (_http, _settings, _time, _logger) = (http, settings, time, logger);
        var labels = settings.Root.IdnHost.Split('.');
        _trustedDomain = labels.Length > 2 ? string.Join('.', labels[1..]) : settings.Root.IdnHost;
        _zone = new Lazy<TimeZoneInfo>(settings.FindZone);
    }

    public async Task<Uri> DiscoverAsync(CalendarCredentials credentials, CancellationToken cancellationToken)
    {
        var principal = await FindAsync(
            "principal", _settings.Root, credentials, CalDavXml.PrincipalQuery(), CalDavXml.Dav + "current-user-principal", cancellationToken).ConfigureAwait(false);
        var home = Collection(await FindAsync(
            "home", principal, credentials, CalDavXml.HomeQuery(), CalDavXml.CalDav + "calendar-home-set", cancellationToken).ConfigureAwait(false));

        var reply = await SendAsync("calendars", s_propfind, home, credentials, new Body(CalDavXml.CalendarsQuery(), XmlType), "1", null, cancellationToken)
            .ConfigureAwait(false);
        var collections = await MultistatusAsync(reply, "calendars", cancellationToken).ConfigureAwait(false);
        if (CalDavXml.CalendarNamed(collections, ICalendarClient.CalendarName) is { } href)
        {
            var calendar = Collection(Resolve(reply.Address, href, "calendars"));
            Trust(calendar, "calendars");
            _logger.CalendarFound(collections.Count);
            return calendar;
        }

        return await CreateAsync(home, credentials, cancellationToken).ConfigureAwait(false);
    }

    // The zone turns times and the 9:00 alarm into UTC (IcsWriter).
    public string EventFormat => _settings.TimeZoneId;

    public Uri EventAddress(Uri calendar, Guid deadlineId)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        return new Uri(Collection(calendar), $"{deadlineId:D}.ics");
    }

    public async Task<RemoteCalendarEvent> PutAsync(
        CalendarCredentials credentials, Uri calendar, CalendarEvent calendarEvent, CalendarPrecondition precondition, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        ArgumentNullException.ThrowIfNull(calendarEvent);
        ArgumentNullException.ThrowIfNull(precondition);
        var target = EventAddress(calendar, calendarEvent.DeadlineId);
        var body = new Body(IcsWriter.Write(calendarEvent, _zone.Value), CalendarType);
        var reply = await SendAsync("put", HttpMethod.Put, target, credentials, body, null, precondition, cancellationToken).ConfigureAwait(false);
        var condition = precondition.MustBeNew ? "new" : precondition.RequiredETag is null ? "always" : "matching";
        switch (reply.Status)
        {
            case HttpStatusCode.Created or HttpStatusCode.NoContent or HttpStatusCode.OK:
                _logger.EventWritten(condition, (int)reply.Status);
                return new RemoteCalendarEvent(reply.Address, reply.ETag);
            case HttpStatusCode.PreconditionFailed:
                _logger.PreconditionFailed(condition);
                throw new CalendarException(CalendarProblem.Conflict, "The event in the calendar is not in the expected state.");
            case HttpStatusCode.Forbidden or HttpStatusCode.Conflict when CalDavXml.ErrorCondition(reply.Text) is { } failed:
                // A CalDAV precondition (RFC 4791, 5.3.2.1), e.g. no-uid-conflict: the calendar is there but refuses this event.
                throw Unexpected("put", failed, (int)reply.Status, CalendarProblem.Refused);
            case HttpStatusCode.NotFound or HttpStatusCode.Conflict:
                // WebDAV answers a write into a missing collection with 409 (RFC 4918, 9.7.1) or 404.
                _logger.UnexpectedAnswer("put", "calendar-missing", (int)reply.Status);
                throw new CalendarException(CalendarProblem.NoCalendar, "The calendar is gone.");
            default:
                throw Unexpected("put", "status", (int)reply.Status);
        }
    }

    public async Task DeleteAsync(CalendarCredentials credentials, Uri eventAddress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(eventAddress);

        // Only events: a collection here (the calendar itself) would be deleted with every event in it.
        if (eventAddress.AbsolutePath.EndsWith('/'))
        {
            throw Unexpected("delete", "collection", 0);
        }

        var reply = await SendAsync("delete", HttpMethod.Delete, eventAddress, credentials, null, null, null, cancellationToken).ConfigureAwait(false);
        if (reply.Status is not (HttpStatusCode.OK or HttpStatusCode.NoContent or HttpStatusCode.NotFound or HttpStatusCode.Gone))
        {
            throw Unexpected("delete", "status", (int)reply.Status);
        }

        _logger.EventDeleted((int)reply.Status);
    }

    public async Task<IReadOnlyList<RemoteCalendarEvent>> ListEtagsAsync(CalendarCredentials credentials, Uri calendar, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        var collection = Collection(calendar);
        var reply = await SendAsync("report", s_report, collection, credentials, new Body(CalDavXml.EtagsQuery(), XmlType), "1", null, cancellationToken)
            .ConfigureAwait(false);
        if (reply.Status == HttpStatusCode.NotFound)
        {
            _logger.UnexpectedAnswer("report", "calendar-missing", (int)reply.Status);
            throw new CalendarException(CalendarProblem.NoCalendar, "The calendar is gone.");
        }

        var responses = await MultistatusAsync(reply, "report", cancellationToken).ConfigureAwait(false);

        // Only resources, never a collection: the calendar may list itself with a version, with or without slash.
        var answered = Collection(reply.Address);
        var events = CalDavXml.Etags(responses)
            .Select(found => new RemoteCalendarEvent(Resolve(reply.Address, found.Href, "report"), found.ETag))
            .Where(found => !found.Href.AbsolutePath.EndsWith('/') && Collection(found.Href) != answered)
            .ToList();
        _logger.VersionsListed(events.Count);
        return events;
    }

    public void Dispose() => _http.Dispose();

    // Relative hrefs of events and the calendar itself need the trailing slash of a collection.
    private static Uri Collection(Uri address) =>
        address.AbsolutePath.EndsWith('/') ? address : new UriBuilder(address) { Path = address.AbsolutePath + "/" }.Uri;

    private async Task<Uri> FindAsync(string operation, Uri target, CalendarCredentials credentials, string query, XName property, CancellationToken cancellationToken)
    {
        var reply = await SendAsync(operation, s_propfind, target, credentials, new Body(query, XmlType), "0", null, cancellationToken).ConfigureAwait(false);
        var responses = await MultistatusAsync(reply, operation, cancellationToken).ConfigureAwait(false);
        var href = CalDavXml.FirstHref(responses, property) ?? throw Unexpected(operation, "property-missing", (int)reply.Status);
        return Resolve(reply.Address, href, operation);
    }

    private async Task<Uri> CreateAsync(Uri home, CalendarCredentials credentials, CancellationToken cancellationToken)
    {
        // A new name, so an old collection that only lost its display name is never overwritten.
        var target = new Uri(home, $"{Guid.NewGuid():D}/");
        var body = new Body(CalDavXml.MakeCalendar(ICalendarClient.CalendarName), XmlType);
        var reply = await SendAsync("mkcalendar", s_mkcalendar, target, credentials, body, null, null, cancellationToken).ConfigureAwait(false);
        switch (reply.Status)
        {
            case HttpStatusCode.Created:
                _logger.CalendarCreated();
                return Collection(reply.Address);
            case HttpStatusCode.Forbidden or HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotImplemented or HttpStatusCode.Conflict:
                _logger.CalendarCreationRefused((int)reply.Status);
                throw new CalendarException(CalendarProblem.NoCalendar, "The calendar service refused to create the calendar.");
            default:
                throw Unexpected("mkcalendar", "status", (int)reply.Status);
        }
    }

    private async Task<IReadOnlyList<CalDavXml.Response>> MultistatusAsync(Reply reply, string operation, CancellationToken cancellationToken)
    {
        if (reply.Status != HttpStatusCode.MultiStatus)
        {
            throw Unexpected(operation, "status", (int)reply.Status);
        }

        try
        {
            return await CalDavXml.ReadMultistatusAsync(reply.Text, cancellationToken).ConfigureAwait(false);
        }
        catch (XmlException)
        {
            // Not kept as the inner exception: its message may quote the answer, which names the account.
            throw Unexpected(operation, "xml", (int)reply.Status);
        }
    }

    private Uri Resolve(Uri address, string href, string operation) =>
        Uri.TryCreate(address, href, out var resolved) ? resolved : throw Unexpected(operation, "href", 0);
}
