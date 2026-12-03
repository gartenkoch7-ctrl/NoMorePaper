using Microsoft.Extensions.Logging.Abstractions;
using NoMorePaper.Application.Calendar;
using NoMorePaper.Infrastructure.Calendar;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Calendar;

/// <summary>
/// Against the real iCloud, only when <c>NOMOREPAPER_TEST_CALDAV_USER</c> and <c>NOMOREPAPER_TEST_CALDAV_PASSWORD</c>
/// (an app-specific password) are set in the shell of whoever runs it; never in the repo, skipped in CI. Finds or
/// creates the calendar "NoMorePaper", writes one made-up event a year ahead, lists, rewrites and deletes it.
/// </summary>
public sealed class ICloudCalDavLiveTests
{
    private const string UserVariable = "NOMOREPAPER_TEST_CALDAV_USER";
    private const string PasswordVariable = "NOMOREPAPER_TEST_CALDAV_PASSWORD";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Calendar_TakesAnEvent_AndGivesItBack()
    {
        var user = Environment.GetEnvironmentVariable(UserVariable);
        var password = Environment.GetEnvironmentVariable(PasswordVariable);
        Assert.SkipWhen(string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(password), $"Set {UserVariable} and {PasswordVariable} to run against iCloud.");
        var credentials = new CalendarCredentials(user!, password!);
        var settings = new CalDavSettings(CalDavSettings.ICloudRoot, CalDavSettings.DefaultTimeZone, CalDavSettings.DefaultTimeout);
        using var client = new CalDavClient(
            new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = Timeout.InfiniteTimeSpan },
            settings,
            TimeProvider.System,
            NullLogger<CalDavClient>.Instance);
        var test = CalDavTestClient.Event(Guid.NewGuid()) with
        {
            Title = "Sonstige: Test NoMorePaper",
            Date = DateOnly.FromDateTime(DateTime.Today).AddYears(1),
            Stamp = DateTimeOffset.UtcNow,
        };

        var calendar = await client.DiscoverAsync(credentials, Ct);
        var written = await client.PutAsync(credentials, calendar, test, CalendarPrecondition.New, Ct);
        try
        {
            var listed = await client.ListEtagsAsync(credentials, calendar, Ct);
            var found = Assert.Single(listed, remote => remote.Href == written.Href);
            var precondition = found.ETag is { } etag ? CalendarPrecondition.Matching(etag) : CalendarPrecondition.Always;
            await client.PutAsync(credentials, calendar, test with { LeadDays = 1 }, precondition, Ct);
            var conflict = await Assert.ThrowsAsync<CalendarException>(() => client.PutAsync(credentials, calendar, test, CalendarPrecondition.New, Ct));
            Assert.Equal(CalendarProblem.Conflict, conflict.Problem);
        }
        finally
        {
            await client.DeleteAsync(credentials, written.Href, Ct);
        }

        Assert.DoesNotContain(await client.ListEtagsAsync(credentials, calendar, Ct), remote => remote.Href == written.Href);
    }
}
