using System.Net;
using NoMorePaper.Application.Calendar;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Calendar;

/// <summary>Finding or creating the calendar "NoMorePaper" (ADR-0028, F11) against a fake CalDAV service.</summary>
public sealed class CalDavDiscoveryTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Discover_FindsTheOwnCalendar_ThroughPrincipalAndHome()
    {
        using var test = new CalDavTestClient();
        test.Fake.MultiStatus(CalDavAnswers.Principal).MultiStatus(CalDavAnswers.HomeSet).MultiStatus(CalDavAnswers.Calendars());

        var calendar = await test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct);

        Assert.Equal(new Uri(CalDavAnswers.OwnCalendar), calendar);
        Assert.Equal(
            [
                ("PROPFIND", CalDavAnswers.Root, "0"),
                ("PROPFIND", "https://caldav.example.test/123456789/principal/", "0"),
                ("PROPFIND", CalDavAnswers.Home, "1"),
            ],
            test.Fake.Requests.Select(request => (request.Method, request.Uri.AbsoluteUri, request.Depth)));
        Assert.All(test.Fake.Requests, request => Assert.Equal(CalDavTestClient.Authorization, request.Authorization));
        Assert.Contains("current-user-principal", test.Fake.Requests[0].Body, StringComparison.Ordinal);
        Assert.Contains("calendar-home-set", test.Fake.Requests[1].Body, StringComparison.Ordinal);
        Assert.Contains("displayname", test.Fake.Requests[2].Body, StringComparison.Ordinal);
        Assert.Equal("application/xml", test.Fake.Requests[0].MediaType);
        Assert.Contains(3052, test.Log.EventIds);
    }

    [Fact]
    public async Task Discover_FindsTheCalendar_WhateverTheCaseOfItsName()
    {
        using var test = new CalDavTestClient();
        test.Fake.MultiStatus(CalDavAnswers.Principal).MultiStatus(CalDavAnswers.HomeSet).MultiStatus(CalDavAnswers.Calendars(" nomorepaper "));

        Assert.Equal(new Uri(CalDavAnswers.OwnCalendar), await test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));
    }

    [Fact]
    public async Task Discover_FindsTheCalendar_WhenItNamesEventsAmongItsComponents()
    {
        using var test = new CalDavTestClient();
        test.Fake.MultiStatus(CalDavAnswers.Principal).MultiStatus(CalDavAnswers.HomeSet).MultiStatus(CalDavAnswers.Calendars(ownComponents: "VEVENT"));

        Assert.Equal(new Uri(CalDavAnswers.OwnCalendar), await test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));
        Assert.Contains("supported-calendar-component-set", test.Fake.Requests[2].Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Discover_PassesOverAListOfReminders_WithTheName()
    {
        using var test = new CalDavTestClient();
        test.Fake.MultiStatus(CalDavAnswers.Principal).MultiStatus(CalDavAnswers.HomeSet).MultiStatus(CalDavAnswers.Calendars(ownComponents: "VTODO"))
            .Reply(HttpStatusCode.Created);

        var calendar = await test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct);

        Assert.NotEqual(new Uri(CalDavAnswers.OwnCalendar), calendar);
        Assert.Equal("MKCALENDAR", test.Fake.Requests[3].Method);
    }

    [Fact]
    public async Task Discover_CreatesTheCalendar_WhenNoCalendarHasTheName()
    {
        // The schedule inbox carries the name too, but is no calendar.
        using var test = new CalDavTestClient();
        test.Fake.MultiStatus(CalDavAnswers.Principal).MultiStatus(CalDavAnswers.HomeSet).MultiStatus(CalDavAnswers.Calendars(null))
            .Reply(HttpStatusCode.Created);

        var calendar = await test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct);

        var create = test.Fake.Requests[3];
        Assert.Equal(("MKCALENDAR", calendar), (create.Method, create.Uri));
        Assert.StartsWith(CalDavAnswers.Home, calendar.AbsoluteUri, StringComparison.Ordinal);
        Assert.EndsWith("/", calendar.AbsoluteUri, StringComparison.Ordinal);
        Assert.NotEqual(CalDavAnswers.Home, calendar.AbsoluteUri);
        Assert.Contains("<D:displayname>NoMorePaper</D:displayname>", create.Body, StringComparison.Ordinal);
        Assert.Contains("<C:comp name=\"VEVENT\" />", create.Body, StringComparison.Ordinal);
        Assert.Equal(CalDavTestClient.Authorization, create.Authorization);
        Assert.Contains(3053, test.Log.EventIds);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.MethodNotAllowed)]
    [InlineData(HttpStatusCode.NotImplemented)]
    public async Task Discover_ReportsNoCalendar_WhenCreatingIsRefused(HttpStatusCode status)
    {
        using var test = new CalDavTestClient();
        test.Fake.MultiStatus(CalDavAnswers.Principal).MultiStatus(CalDavAnswers.HomeSet).MultiStatus(CalDavAnswers.Calendars(null)).Reply(status);

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));

        Assert.Equal(CalendarProblem.NoCalendar, failure.Problem);
        Assert.Contains(3054, test.Log.EventIds);
    }

    [Fact]
    public async Task Discover_ReportsAuth_WhenTheCredentialsAreRefused()
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(HttpStatusCode.Unauthorized);

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));

        Assert.Equal(CalendarProblem.Auth, failure.Problem);
        Assert.Single(test.Fake.Requests);
        Assert.Contains(3055, test.Log.EventIds);
    }

    [Theory]
    [InlineData("household:example", "secret")]
    [InlineData(" ", "secret")]
    [InlineData("household@example.test", "")]
    public async Task Discover_ReportsAuth_ForUnusableCredentials_WithoutAsking(string appleId, string password)
    {
        using var test = new CalDavTestClient();

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DiscoverAsync(new CalendarCredentials(appleId, password), Ct));

        Assert.Equal(CalendarProblem.Auth, failure.Problem);
        Assert.Empty(test.Fake.Requests);
    }

    [Theory]
    [InlineData(CalDavAnswers.NoPrincipal)]
    [InlineData("<multistatus xmlns=\"DAV:\"><response>")]
    [InlineData("<error xmlns=\"DAV:\"/>")]
    [InlineData("<?xml version=\"1.0\"?><!DOCTYPE m [<!ENTITY x SYSTEM \"file:///etc/passwd\">]><multistatus xmlns=\"DAV:\">&x;</multistatus>")]
    public async Task Discover_ReportsProtocol_ForAnUnusableAnswer(string answer)
    {
        using var test = new CalDavTestClient();
        test.Fake.MultiStatus(answer);

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));

        Assert.Equal(CalendarProblem.Protocol, failure.Problem);
        Assert.Null(failure.InnerException);
        Assert.Contains(3057, test.Log.EventIds);
    }

    [Theory]
    [InlineData("https://caldav.example.org/123456789/calendars/")]
    [InlineData("https://example.test.evil.example/123456789/calendars/")]
    [InlineData("http://p42-caldav.example.test/123456789/calendars/")]
    public async Task Discover_SendsNoCredentials_ToAHomeOutsideTheService(string home)
    {
        using var test = new CalDavTestClient();
        test.Fake.MultiStatus(CalDavAnswers.Principal).MultiStatus(CalDavAnswers.HomeSet.Replace(CalDavAnswers.HomeHref, home, StringComparison.Ordinal));

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));

        Assert.Equal(CalendarProblem.Protocol, failure.Problem);
        Assert.Equal(2, test.Fake.Requests.Count);
        Assert.Contains(3061, test.Log.EventIds);
    }

    [Fact]
    public async Task Discover_FollowsARedirect_WithinTheService_AndKeepsTheSignIn()
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(HttpStatusCode.MovedPermanently, headers: response => response.Headers.Location = new Uri("https://p07-caldav.example.test/"))
            .MultiStatus(CalDavAnswers.Principal).MultiStatus(CalDavAnswers.HomeSet).MultiStatus(CalDavAnswers.Calendars());

        await test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct);

        Assert.Equal(("PROPFIND", "https://p07-caldav.example.test/"), (test.Fake.Requests[1].Method, test.Fake.Requests[1].Uri.AbsoluteUri));
        Assert.Equal(CalDavTestClient.Authorization, test.Fake.Requests[1].Authorization);

        // The principal's relative href is read against the address that answered.
        Assert.Equal("https://p07-caldav.example.test/123456789/principal/", test.Fake.Requests[2].Uri.AbsoluteUri);
    }

    [Fact]
    public async Task Discover_DoesNotFollowARedirect_OutOfTheService()
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(HttpStatusCode.Found, headers: response => response.Headers.Location = new Uri("https://login.example.org/"));

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));

        Assert.Equal(CalendarProblem.Protocol, failure.Problem);
        Assert.Single(test.Fake.Requests);
    }

    [Fact]
    public async Task Discover_StopsAfterThreeRedirects()
    {
        using var test = new CalDavTestClient();
        for (var hop = 0; hop < 4; hop++)
        {
            test.Fake.Reply(HttpStatusCode.TemporaryRedirect, headers: response => response.Headers.Location = new Uri("/again/", UriKind.Relative));
        }

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));

        Assert.Equal(CalendarProblem.Protocol, failure.Problem);
        Assert.Equal(4, test.Fake.Requests.Count);
    }
}
