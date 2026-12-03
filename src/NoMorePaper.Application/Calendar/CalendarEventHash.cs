using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace NoMorePaper.Application.Calendar;

/// <summary>
/// SHA-256 of an event's values as 64 lowercase hex digits (<c>calendar_events.content_hash</c>): the same
/// deadline gives the same hash, so it is written again only when something shown changes. Pure logic.
/// </summary>
public static class CalendarEventHash
{
    // Raise when the way events are written changes, so every event is written once more.
    private const string Version = "1";

    /// <summary>
    /// The hash of an event remembered before it is written: no hex digits, so it matches no event and the next run
    /// writes it again.
    /// </summary>
    public static readonly string Pending = new('-', 64);

    /// <param name="format">What else shapes the written event (<see cref="ICalendarClient.EventFormat"/>).</param>
    public static string Of(CalendarEvent calendarEvent, string format = "")
    {
        ArgumentNullException.ThrowIfNull(calendarEvent);
        var text = string.Join(
            '\n',
            Version,
            format,
            calendarEvent.DeadlineId.ToString("D"),
            calendarEvent.Title,
            calendarEvent.Link?.AbsoluteUri ?? string.Empty,
            calendarEvent.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            calendarEvent.Time?.ToString("HH:mm:ss", CultureInfo.InvariantCulture) ?? string.Empty,
            calendarEvent.LeadDays.ToString(CultureInfo.InvariantCulture),
            calendarEvent.Stamp.UtcTicks.ToString(CultureInfo.InvariantCulture));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
