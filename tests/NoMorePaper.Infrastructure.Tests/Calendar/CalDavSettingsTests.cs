using System.Net;
using Microsoft.Extensions.Configuration;
using NoMorePaper.Application.Calendar;
using NoMorePaper.Infrastructure.Calendar;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Calendar;

/// <summary>Settings of the CalDAV client: iCloud as root, the household's time zone.</summary>
public sealed class CalDavSettingsTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void Read_WithoutConfiguration_UsesICloudAndBerlin()
    {
        var settings = CalDavSettings.Read(new ConfigurationBuilder().Build());

        Assert.Equal(new CalDavSettings(new Uri("https://caldav.icloud.com/"), "Europe/Berlin", TimeSpan.FromSeconds(30)), settings);
        Assert.Equal(TimeSpan.FromHours(1), settings.FindZone().GetUtcOffset(new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public void Read_TakesTheConfiguredZone()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [CalDavSettings.TimeZoneKey] = " Europe/Vienna " })
            .Build();

        Assert.Equal("Europe/Vienna", CalDavSettings.Read(configuration).TimeZoneId);
    }

    [Fact]
    public async Task AnUnknownZone_FailsWriting_ButNotConnecting()
    {
        using var test = new CalDavTestClient(zone: "Mars/Olympus_Mons");
        test.Fake.MultiStatus(CalDavAnswers.Principal).MultiStatus(CalDavAnswers.HomeSet).MultiStatus(CalDavAnswers.Calendars())
            .Reply(HttpStatusCode.NoContent);

        var calendar = await test.Client.DiscoverAsync(CalDavTestClient.Credentials, Ct);
        await test.Client.DeleteAsync(CalDavTestClient.Credentials, new Uri(calendar, "x.ics"), Ct);
        await Assert.ThrowsAsync<InvalidOperationException>(() => test.Client.PutAsync(
            CalDavTestClient.Credentials, calendar, CalDavTestClient.Event(), CalendarPrecondition.Always, Ct));

        Assert.Equal(4, test.Fake.Requests.Count);
    }
}
