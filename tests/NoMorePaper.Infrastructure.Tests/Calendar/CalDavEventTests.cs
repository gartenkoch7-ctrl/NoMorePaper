using System.Net;
using NoMorePaper.Application.Calendar;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Calendar;

/// <summary>Writing, deleting and listing events against a fake CalDAV service.</summary>
public sealed class CalDavEventTests
{
    private const string EventAddress = CalDavAnswers.OwnCalendar + "11111111-1111-1111-1111-111111111111.ics";

    private static readonly Uri s_calendar = new(CalDavAnswers.OwnCalendar);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Put_New_WritesTheEventOnlyWhenAbsent_AndReturnsItsVersion()
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(HttpStatusCode.Created, headers: response => response.Headers.TryAddWithoutValidation("ETag", "\"C=101@U=a1b2\""));

        var written = await test.Client.PutAsync(CalDavTestClient.Credentials, s_calendar, CalDavTestClient.Event(), CalendarPrecondition.New, Ct);

        Assert.Equal(new RemoteCalendarEvent(new Uri(EventAddress), "\"C=101@U=a1b2\""), written);
        var put = Assert.Single(test.Fake.Requests);
        Assert.Equal(("PUT", EventAddress, "*", null), (put.Method, put.Uri.AbsoluteUri, put.IfNoneMatch, put.IfMatch));
        Assert.Equal(("text/calendar", CalDavTestClient.Authorization), (put.MediaType, put.Authorization));
        Assert.StartsWith("BEGIN:VCALENDAR\r\n", put.Body, StringComparison.Ordinal);
        Assert.Contains("UID:11111111-1111-1111-1111-111111111111@nomorepaper\r\n", put.Body, StringComparison.Ordinal);
        Assert.Contains(3062, test.Log.EventIds);
    }

    [Fact]
    public async Task Put_Matching_WritesOverTheKnownVersion_EvenWithoutANewOne()
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(HttpStatusCode.NoContent);

        var written = await test.Client.PutAsync(
            CalDavTestClient.Credentials, s_calendar, CalDavTestClient.Event(), CalendarPrecondition.Matching("\"C=101@U=a1b2\""), Ct);

        Assert.Null(written.ETag);
        Assert.Equal(("\"C=101@U=a1b2\"", null), (test.Fake.Requests[0].IfMatch, test.Fake.Requests[0].IfNoneMatch));
    }

    [Fact]
    public async Task Put_Always_WritesWithoutCondition_IntoACalendarGivenWithoutSlash()
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(HttpStatusCode.OK, headers: response => response.Headers.TryAddWithoutValidation("ETag", "unquoted-1"));

        var written = await test.Client.PutAsync(
            CalDavTestClient.Credentials, new Uri(CalDavAnswers.OwnCalendar.TrimEnd('/')), CalDavTestClient.Event(), CalendarPrecondition.Always, Ct);

        Assert.Equal(new RemoteCalendarEvent(new Uri(EventAddress), "unquoted-1"), written);
        Assert.Equal((null, null), (test.Fake.Requests[0].IfMatch, test.Fake.Requests[0].IfNoneMatch));
    }

    [Theory]
    [InlineData(HttpStatusCode.PreconditionFailed, CalendarProblem.Conflict)]
    [InlineData(HttpStatusCode.NotFound, CalendarProblem.NoCalendar)]
    [InlineData(HttpStatusCode.Conflict, CalendarProblem.NoCalendar)]
    [InlineData(HttpStatusCode.Forbidden, CalendarProblem.Refused)]
    [InlineData(HttpStatusCode.BadRequest, CalendarProblem.Protocol)]
    [InlineData(HttpStatusCode.Unauthorized, CalendarProblem.Auth)]
    [InlineData(HttpStatusCode.InsufficientStorage, CalendarProblem.Refused)]
    public async Task Put_ReportsTheProblem_OfAFailedWrite(HttpStatusCode status, CalendarProblem problem)
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(status);

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.PutAsync(
            CalDavTestClient.Credentials, s_calendar, CalDavTestClient.Event(), CalendarPrecondition.Matching("\"1\""), Ct));

        Assert.Equal(problem, failure.Problem);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "no-uid-conflict")]
    [InlineData(HttpStatusCode.Forbidden, "valid-calendar-data")]
    public async Task Put_ReportsRefused_WhenTheCalendarNamesAFailedPrecondition(HttpStatusCode status, string condition)
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(status, $"""
            <?xml version="1.0" encoding="utf-8"?>
            <D:error xmlns:D="DAV:" xmlns:C="urn:ietf:params:xml:ns:caldav"><C:{condition}><D:href>/123456789/calendars/x.ics</D:href></C:{condition}></D:error>
            """);

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.PutAsync(
            CalDavTestClient.Credentials, s_calendar, CalDavTestClient.Event(), CalendarPrecondition.New, Ct));

        Assert.Equal(CalendarProblem.Refused, failure.Problem);
        var message = Assert.Single(test.Log.Messages);
        Assert.Contains(condition, message, StringComparison.Ordinal);
        Assert.DoesNotContain("123456789", message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent)]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Gone)]
    public async Task Delete_Succeeds_AlsoWhenTheEventIsGone(HttpStatusCode status)
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(status);

        await test.Client.DeleteAsync(CalDavTestClient.Credentials, new Uri(EventAddress), Ct);

        var delete = Assert.Single(test.Fake.Requests);
        Assert.Equal(("DELETE", EventAddress, CalDavTestClient.Authorization), (delete.Method, delete.Uri.AbsoluteUri, delete.Authorization));
        Assert.Equal((null, null), (delete.IfMatch, delete.IfNoneMatch));
        Assert.Contains(3064, test.Log.EventIds);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, CalendarProblem.Refused)]
    [InlineData(HttpStatusCode.Conflict, CalendarProblem.Protocol)]
    [InlineData(HttpStatusCode.BadGateway, CalendarProblem.Network)]
    public async Task Delete_ReportsTheProblem_OfAFailedDelete(HttpStatusCode status, CalendarProblem problem)
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(status);

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DeleteAsync(CalDavTestClient.Credentials, new Uri(EventAddress), Ct));

        Assert.Equal(problem, failure.Problem);
    }

    [Fact]
    public async Task Delete_SendsNoCredentials_ToAnAddressOutsideTheService()
    {
        using var test = new CalDavTestClient();

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DeleteAsync(
            CalDavTestClient.Credentials, new Uri("https://calendar.example.org/x.ics"), Ct));

        Assert.Equal(CalendarProblem.Protocol, failure.Problem);
        Assert.Empty(test.Fake.Requests);
    }

    [Fact]
    public async Task Delete_NeverDeletesACollection()
    {
        using var test = new CalDavTestClient();

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DeleteAsync(CalDavTestClient.Credentials, s_calendar, Ct));

        Assert.Equal(CalendarProblem.Protocol, failure.Problem);
        Assert.Empty(test.Fake.Requests);
    }

    [Fact]
    public async Task ListEtags_ReturnsEveryEventWithAVersion_AsAbsoluteAddresses()
    {
        using var test = new CalDavTestClient();
        test.Fake.MultiStatus(CalDavAnswers.Etags);

        var events = await test.Client.ListEtagsAsync(CalDavTestClient.Credentials, s_calendar, Ct);

        Assert.Equal(
            [
                new RemoteCalendarEvent(new Uri(EventAddress), "\"C=101@U=a1b2\""),
                new RemoteCalendarEvent(new Uri(CalDavAnswers.OwnCalendar + "22222222-2222-2222-2222-222222222222.ics"), "\"C=102@U=a1b2\""),
            ],
            events);
        var report = Assert.Single(test.Fake.Requests);
        Assert.Equal(("REPORT", CalDavAnswers.OwnCalendar, "1"), (report.Method, report.Uri.AbsoluteUri, report.Depth));
        Assert.Contains("calendar-query", report.Body, StringComparison.Ordinal);
        Assert.Contains("getetag", report.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("calendar-data", report.Body, StringComparison.Ordinal);
        Assert.Contains(3065, test.Log.EventIds);
    }

    [Theory]
    [InlineData("8c2f5f0e-1d1b-4a63-9a43-1f0b1f6d2c11/</href>")]
    [InlineData("8c2f5f0e-1d1b-4a63-9a43-1f0b1f6d2c11</href>")]
    public async Task ListEtags_LeavesOutTheCalendar_WhenItCarriesAVersion(string calendarHrefEnd)
    {
        using var test = new CalDavTestClient();
        test.Fake.MultiStatus(CalDavAnswers.Etags
            .Replace("8c2f5f0e-1d1b-4a63-9a43-1f0b1f6d2c11/</href>", calendarHrefEnd, StringComparison.Ordinal)
            .Replace("<prop><getetag/></prop><status>HTTP/1.1 404 Not Found</status>", "<prop><getetag>\"ctag-7\"</getetag></prop><status>HTTP/1.1 200 OK</status>", StringComparison.Ordinal));

        var events = await test.Client.ListEtagsAsync(CalDavTestClient.Credentials, s_calendar, Ct);

        // Both versionless entries got a version now; only the calendar itself is left out.
        Assert.Equal(3, events.Count);
        Assert.DoesNotContain(events, found => found.Href == s_calendar);
    }

    [Fact]
    public async Task ListEtags_ReportsNoCalendar_WhenTheCalendarIsGone()
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(HttpStatusCode.NotFound);

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.ListEtagsAsync(CalDavTestClient.Credentials, s_calendar, Ct));

        Assert.Equal(CalendarProblem.NoCalendar, failure.Problem);
    }
}
