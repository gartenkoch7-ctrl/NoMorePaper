using System.Globalization;
using System.Text;
using NoMorePaper.Application.Calendar;

namespace NoMorePaper.Infrastructure.Calendar;

/// <summary>
/// A <see cref="CalendarEvent"/> as iCalendar text (RFC 5545, the part a deadline needs): one VEVENT with UID,
/// title, link and one alarm. Lines end with CRLF and are folded at 75 octets without splitting a character.
/// The same event and zone always give the same text.
/// </summary>
public static class IcsWriter
{
    /// <summary>The alarm rings at this hour, local time, on the day of the reminder (ADR-0028).</summary>
    public const int AlarmHour = 9;

    /// <summary>Longest line in octets, line break excluded (RFC 5545, 3.1).</summary>
    public const int MaxLineOctets = 75;

    private const string UtcFormat = "yyyyMMdd'T'HHmmss'Z'";
    private const string DateFormat = "yyyyMMdd";

    /// <summary>An appointment with a time lasts this long.</summary>
    private static readonly TimeSpan s_appointmentLength = TimeSpan.FromHours(1);

    /// <param name="zone">The household's time zone: the local time of an appointment and of the alarm.</param>
    public static string Write(CalendarEvent calendarEvent, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(calendarEvent);
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentOutOfRangeException.ThrowIfNegative(calendarEvent.LeadDays);

        List<string> lines =
        [
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//NoMorePaper//Deadlines//DE",
            "CALSCALE:GREGORIAN",
            "BEGIN:VEVENT",
            "UID:" + calendarEvent.Uid,
            "DTSTAMP:" + Utc(calendarEvent.Stamp),
        ];
        var title = Text(calendarEvent.Title);
        lines.AddRange(Times(calendarEvent, zone, out var trigger));
        lines.Add("SUMMARY:" + title);
        if (calendarEvent.Link is { } link)
        {
            // URL is of type URI (no escaping); DESCRIPTION is text and carries only the link (F9).
            lines.Add("URL:" + link.AbsoluteUri);
            lines.Add("DESCRIPTION:" + Text(link.AbsoluteUri));
        }

        lines.AddRange(["BEGIN:VALARM", "ACTION:DISPLAY", "DESCRIPTION:" + title, "TRIGGER:" + trigger, "END:VALARM"]);
        lines.AddRange(["END:VEVENT", "END:VCALENDAR"]);

        var ics = new StringBuilder();
        foreach (var line in lines)
        {
            Fold(line, ics);
        }

        return ics.ToString();
    }

    /// <summary>Escapes a text value (RFC 5545, 3.3.11); other control characters are dropped.</summary>
    public static string Text(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var text = new StringBuilder(value.Length);
        var normalized = value.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        foreach (var character in normalized)
        {
            switch (character)
            {
                case '\\' or ';' or ',':
                    text.Append('\\').Append(character);
                    break;
                case '\n':
                    text.Append("\\n");
                    break;
                case < ' ' or '\u007f':
                    break;
                default:
                    text.Append(character);
                    break;
            }
        }

        return text.ToString();
    }

    /// <summary>A relative alarm time (RFC 5545, 3.3.6), e.g. <c>-P2DT15H</c> before or <c>PT9H</c> after the start.</summary>
    /// <param name="withDays">
    /// <c>false</c> writes whole days as hours (<c>-PT41H30M</c>): exact time, which no client can read as a
    /// local day across a change to or from summer time.
    /// </param>
    public static string Duration(TimeSpan offset, bool withDays = true)
    {
        var span = offset.Duration();
        var days = withDays ? span.Days : 0;
        var hours = withDays ? span.Hours : (int)span.TotalHours;
        var duration = new StringBuilder(offset < TimeSpan.Zero ? "-P" : "P");
        if (days > 0)
        {
            duration.Append(days.ToString(CultureInfo.InvariantCulture)).Append('D');
        }

        if (hours > 0 || span.Minutes > 0 || days == 0)
        {
            duration.Append('T');
            if (hours > 0 || span.Minutes == 0)
            {
                duration.Append(hours.ToString(CultureInfo.InvariantCulture)).Append('H');
            }

            if (span.Minutes > 0)
            {
                duration.Append(span.Minutes.ToString(CultureInfo.InvariantCulture)).Append('M');
            }
        }

        return duration.ToString();
    }

    // All-day: the alarm is relative to the floating midnight of the day, so it rings at 9:00 wherever the
    // phone is (accepted: with no lead, on the two days the clocks change, PT9H rings at 10:00 or 8:00).
    // With a time: start and end in UTC, the alarm at 9:00 local time on the day of the reminder, as exact hours.
    private static IEnumerable<string> Times(CalendarEvent calendarEvent, TimeZoneInfo zone, out string trigger)
    {
        var alarm = TimeSpan.FromHours(AlarmHour) - TimeSpan.FromDays(calendarEvent.LeadDays);
        if (calendarEvent.Time is not { } time)
        {
            trigger = Duration(alarm);
            return
            [
                "DTSTART;VALUE=DATE:" + calendarEvent.Date.ToString(DateFormat, CultureInfo.InvariantCulture),
                "DTEND;VALUE=DATE:" + calendarEvent.Date.AddDays(1).ToString(DateFormat, CultureInfo.InvariantCulture),
                "TRANSP:TRANSPARENT",
            ];
        }

        var start = ToUtc(calendarEvent.Date.ToDateTime(time), zone);
        var alarmAt = ToUtc(calendarEvent.Date.ToDateTime(TimeOnly.MinValue) + alarm, zone);

        // An early appointment on the day of the reminder would be over by 9:00; it rings an hour before instead.
        trigger = Duration(alarmAt < start ? alarmAt - start : -s_appointmentLength, withDays: false);
        return ["DTSTART:" + Utc(start), "DTEND:" + Utc(start + s_appointmentLength)];
    }

    private static DateTimeOffset ToUtc(DateTime local, TimeZoneInfo zone)
    {
        // A time skipped by the change to summer time does not exist; the clock shows it an hour later.
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(unspecified))
        {
            unspecified = unspecified.AddHours(1);
        }

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(unspecified, zone), TimeSpan.Zero);
    }

    private static string Utc(DateTimeOffset value) => value.UtcDateTime.ToString(UtcFormat, CultureInfo.InvariantCulture);

    // Folding counts UTF-8 octets; a continuation line starts with a space, which counts too.
    private static void Fold(string line, StringBuilder ics)
    {
        var octets = 0;
        foreach (var rune in line.EnumerateRunes())
        {
            var size = rune.Utf8SequenceLength;
            if (octets + size > MaxLineOctets)
            {
                ics.Append("\r\n ");
                octets = 1;
            }

            ics.Append(rune.ToString());
            octets += size;
        }

        ics.Append("\r\n");
    }
}
