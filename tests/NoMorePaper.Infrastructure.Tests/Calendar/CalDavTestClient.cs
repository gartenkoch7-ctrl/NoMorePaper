using NoMorePaper.Application.Calendar;
using NoMorePaper.Infrastructure.Calendar;

namespace NoMorePaper.Infrastructure.Tests.Calendar;

/// <summary>A <see cref="CalDavClient"/> against a <see cref="FakeCalDavHandler"/> with made-up credentials.</summary>
internal sealed class CalDavTestClient : IDisposable
{
    public static readonly CalendarCredentials Credentials = new("household@example.test", "abcd-efgh-ijkl-mnop");

    /// <summary>Basic authentication of <see cref="Credentials"/>.</summary>
    public const string Authorization = "Basic aG91c2Vob2xkQGV4YW1wbGUudGVzdDphYmNkLWVmZ2gtaWprbC1tbm9w";

    public static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    public CalDavTestClient(TimeSpan? timeout = null, TimeProvider? time = null, string zone = CalDavSettings.DefaultTimeZone, long maxAnswerBytes = 1024 * 1024)
    {
        var settings = new CalDavSettings(new Uri(CalDavAnswers.Root), zone, timeout ?? CalDavSettings.DefaultTimeout);
        var http = new HttpClient(Fake) { Timeout = Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = maxAnswerBytes };
        Client = new CalDavClient(http, settings, time ?? TimeProvider.System, Log);
    }

    public FakeCalDavHandler Fake { get; } = new();

    public RecordingLogger<CalDavClient> Log { get; } = new();

    public CalDavClient Client { get; }

    public static CalendarEvent Event(Guid? id = null) => new(
        id ?? Guid.Parse("11111111-1111-1111-1111-111111111111"),
        "Zahlung: Stadtwerke",
        new Uri("https://nomorepaper.example.test/dokumente/0f0e0d0c-0b0a-0908-0706-050403020100"),
        new DateOnly(2026, 12, 15),
        null,
        3,
        new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero));

    public void Dispose() => Client.Dispose();
}
