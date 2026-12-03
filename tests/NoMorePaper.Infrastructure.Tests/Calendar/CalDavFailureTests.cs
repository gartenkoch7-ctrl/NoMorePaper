using System.Net;
using System.Net.Http.Headers;
using NoMorePaper.Application.Calendar;
using NoMorePaper.Infrastructure.Tests.Processing;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Calendar;

/// <summary>Failures every request shares (throttling, server, network, time limit), and what reaches the log.</summary>
public sealed class CalDavFailureTests
{
    private static readonly Uri s_calendar = new(CalDavAnswers.OwnCalendar);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TooManyRequests_IsThrottled_WithTheWaitTheServerAsked()
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(HttpStatusCode.TooManyRequests, headers: response => response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(120)));

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.ListEtagsAsync(CalDavTestClient.Credentials, s_calendar, Ct));

        Assert.Equal((CalendarProblem.Throttled, TimeSpan.FromSeconds(120)), (failure.Problem, failure.RetryAfter));
        Assert.Contains(3056, test.Log.EventIds);
    }

    [Fact]
    public async Task ServiceUnavailable_IsThrottled_UntilTheDateTheServerNamed()
    {
        var now = new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
        using var test = new CalDavTestClient(time: new ManualTimeProvider(now));
        test.Fake.Reply(HttpStatusCode.ServiceUnavailable, headers: response => response.Headers.RetryAfter = new RetryConditionHeaderValue(now.AddMinutes(10)));

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));

        Assert.Equal((CalendarProblem.Throttled, TimeSpan.FromMinutes(10)), (failure.Problem, failure.RetryAfter));
    }

    [Fact]
    public async Task ServiceUnavailable_WithoutAWait_LeavesTheWaitToTheCaller()
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(HttpStatusCode.ServiceUnavailable);

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));

        Assert.Equal((CalendarProblem.Throttled, (TimeSpan?)null), (failure.Problem, failure.RetryAfter));
    }

    [Fact]
    public async Task ServerError_IsANetworkProblem()
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(HttpStatusCode.InternalServerError);

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));

        Assert.Equal(CalendarProblem.Network, failure.Problem);
        Assert.Contains(3060, test.Log.EventIds);
    }

    [Fact]
    public async Task Unreachable_IsANetworkProblem()
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(_ => throw new HttpRequestException("No such host is known. (caldav.example.test:443)"));

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));

        Assert.Equal(CalendarProblem.Network, failure.Problem);
        Assert.Contains(3058, test.Log.EventIds);
    }

    [Fact]
    public async Task AnAnswerTooLarge_IsAProtocolProblem()
    {
        using var test = new CalDavTestClient(maxAnswerBytes: 64);
        test.Fake.MultiStatus(CalDavAnswers.Principal);

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));

        Assert.Equal(CalendarProblem.Protocol, failure.Problem);
    }

    [Fact]
    public async Task AnAnswerInAnUnknownCharset_IsAProtocolProblem()
    {
        using var test = new CalDavTestClient();
        test.Fake.Reply(HttpStatusCode.MultiStatus, CalDavAnswers.Principal, response => response.Content.Headers.ContentType!.CharSet = "x-unknown-8");

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));

        Assert.Equal(CalendarProblem.Protocol, failure.Problem);
    }

    [Fact]
    public async Task NoAnswerInTime_IsANetworkProblem()
    {
        using var test = new CalDavTestClient(timeout: TimeSpan.FromMilliseconds(100));
        test.Fake.Reply(async cancellationToken =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.MultiStatus);
        });

        var failure = await Assert.ThrowsAsync<CalendarException>(() => test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));

        Assert.Equal(CalendarProblem.Network, failure.Problem);
        Assert.Contains(3059, test.Log.EventIds);
    }

    [Fact]
    public async Task CancelledByTheCaller_StaysCancelled()
    {
        using var test = new CalDavTestClient();
        using var cancel = new CancellationTokenSource();
        test.Fake.Reply(async cancellationToken =>
        {
            await cancel.CancelAsync();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.MultiStatus);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => test.Client.DiscoverAsync(CalDavTestClient.Credentials, cancel.Token));
    }

    [Fact]
    public async Task TheLog_NamesNoAccount_NoAddress_AndNoEvent()
    {
        using var test = new CalDavTestClient();
        test.Fake.MultiStatus(CalDavAnswers.Principal).MultiStatus(CalDavAnswers.HomeSet).MultiStatus(CalDavAnswers.Calendars(null))
            .Reply(HttpStatusCode.Forbidden)
            .Reply(HttpStatusCode.Created)
            .Reply(HttpStatusCode.PreconditionFailed)
            .Reply(HttpStatusCode.Unauthorized)
            .Reply(_ => throw new HttpRequestException("No such host is known. (p42-caldav.example.test:443)"));

        await Assert.ThrowsAsync<CalendarException>(() => test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct));
        await test.Client.PutAsync(CalDavTestClient.Credentials, s_calendar, CalDavTestClient.Event(), CalendarPrecondition.New, Ct);
        await Assert.ThrowsAsync<CalendarException>(() => test.Client.PutAsync(
            CalDavTestClient.Credentials, s_calendar, CalDavTestClient.Event(), CalendarPrecondition.Matching("\"1\""), Ct));
        await Assert.ThrowsAsync<CalendarException>(() => test.Client.ListEtagsAsync(CalDavTestClient.Credentials, s_calendar, Ct));
        await Assert.ThrowsAsync<CalendarException>(() => test.Client.ListEtagsAsync(CalDavTestClient.Credentials, s_calendar, Ct));

        Assert.Equal([3054, 3062, 3063, 3055, 3058], test.Log.EventIds);
        foreach (var forbidden in new[] { "household", "abcd-efgh", "example.test", "123456789", "Stadtwerke", "11111111", "dokumente" })
        {
            Assert.DoesNotContain(test.Log.Messages, message => message.Contains(forbidden, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void Credentials_DoNotPrintThemselves()
    {
        Assert.Equal("CalendarCredentials", CalDavTestClient.Credentials.ToString());
    }
}
