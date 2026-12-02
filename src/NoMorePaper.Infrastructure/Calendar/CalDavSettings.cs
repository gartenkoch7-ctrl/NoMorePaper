using Microsoft.Extensions.Configuration;

namespace NoMorePaper.Infrastructure.Calendar;

/// <summary>Where and how the <see cref="CalDavClient"/> talks to the calendar.</summary>
/// <param name="Root">Where discovery starts; credentials go only to this host and its siblings (see <see cref="CalDavClient"/>).</param>
/// <param name="TimeZoneId">
/// IANA name of the household's time zone: times of appointments and the alarm at 9:00 (ADR-0028). Looked up
/// only when an event is written, so a host without time zone data can still connect and delete.
/// </param>
/// <param name="Timeout">Time limit of one request.</param>
public sealed record CalDavSettings(Uri Root, string TimeZoneId, TimeSpan Timeout)
{
    /// <summary>IANA name of the household's time zone (env <c>NoMorePaper__TimeZone</c>).</summary>
    public const string TimeZoneKey = "NoMorePaper:TimeZone";

    public const string DefaultTimeZone = "Europe/Berlin";

    /// <summary>The CalDAV service of iCloud.</summary>
    public static readonly Uri ICloudRoot = new("https://caldav.icloud.com/");

    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    public static CalDavSettings Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var zone = configuration[TimeZoneKey] is { } configured && !string.IsNullOrWhiteSpace(configured) ? configured.Trim() : DefaultTimeZone;
        return new(ICloudRoot, zone, DefaultTimeout);
    }

    /// <exception cref="InvalidOperationException">The time zone is unknown on this host.</exception>
    public TimeZoneInfo FindZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
        }
        catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            throw new InvalidOperationException(
                $"Time zone '{TimeZoneId}' ({TimeZoneKey}) is unknown; use an IANA name such as {DefaultTimeZone} and make sure the host has time zone data.",
                exception);
        }
    }
}
