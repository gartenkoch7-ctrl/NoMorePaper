using System.Globalization;
using System.Text;
using NoMorePaper.Infrastructure.Calendar;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Calendar;

/// <summary>The event text (RFC 5545 subset): content, times, alarm, escaping and folding.</summary>
public sealed class IcsWriterTests
{
    private const string Link = "https://nomorepaper.example.test/dokumente/0f0e0d0c-0b0a-0908-0706-050403020100";

    [Fact]
    public void Write_AllDay_GivesTitleLinkAndAlarm_AndNothingElse()
    {
        var lines = Unfold(IcsWriter.Write(CalDavTestClient.Event(), CalDavTestClient.Berlin));

        Assert.Equal(
            [
                "BEGIN:VCALENDAR",
                "VERSION:2.0",
                "PRODID:-//NoMorePaper//Deadlines//DE",
                "CALSCALE:GREGORIAN",
                "BEGIN:VEVENT",
                "UID:11111111-1111-1111-1111-111111111111@nomorepaper",
                "DTSTAMP:20261202T100000Z",
                "DTSTART;VALUE=DATE:20261215",
                "DTEND;VALUE=DATE:20261216",
                "TRANSP:TRANSPARENT",
                "SUMMARY:Zahlung: Stadtwerke",
                "URL:" + Link,
                "DESCRIPTION:" + Link,
                "BEGIN:VALARM",
                "ACTION:DISPLAY",
                "DESCRIPTION:Zahlung: Stadtwerke",
                "TRIGGER:-P2DT15H",
                "END:VALARM",
                "END:VEVENT",
                "END:VCALENDAR",
            ],
            lines);
    }

    [Theory]
    [InlineData(0, "TRIGGER:PT9H")]
    [InlineData(1, "TRIGGER:-PT15H")]
    [InlineData(14, "TRIGGER:-P13DT15H")]
    public void Write_AllDay_RingsAtNine_OnTheDayOfTheReminder(int leadDays, string trigger)
    {
        var lines = Unfold(IcsWriter.Write(CalDavTestClient.Event() with { LeadDays = leadDays }, CalDavTestClient.Berlin));

        Assert.Contains(trigger, lines);
    }

    [Theory]
    [InlineData("2026-12-15", "10:30", 1, "20261215T093000Z", "20261215T103000Z", "-PT25H30M")]
    [InlineData("2026-07-01", "14:00", 0, "20260701T120000Z", "20260701T130000Z", "-PT5H")]
    [InlineData("2026-07-01", "08:00", 0, "20260701T060000Z", "20260701T070000Z", "-PT1H")]
    [InlineData("2026-03-29", "02:30", 2, "20260329T013000Z", "20260329T023000Z", "-PT41H30M")]
    public void Write_Appointment_LastsAnHourInUtc_AndRingsAtNineLocal(
        string date, string time, int leadDays, string start, string end, string trigger)
    {
        var appointment = CalDavTestClient.Event() with { Date = DateOnly.Parse(date, CultureInfo.InvariantCulture), Time = TimeOnly.Parse(time, CultureInfo.InvariantCulture), LeadDays = leadDays };

        var lines = Unfold(IcsWriter.Write(appointment, CalDavTestClient.Berlin));

        Assert.Contains("DTSTART:" + start, lines);
        Assert.Contains("DTEND:" + end, lines);
        Assert.Contains("TRIGGER:" + trigger, lines);
        Assert.DoesNotContain(lines, line => line.StartsWith("TRANSP", StringComparison.Ordinal) || line.Contains("VALUE=DATE", StringComparison.Ordinal));
    }

    [Fact]
    public void Write_EscapesTheTitle_AndDropsControlCharacters()
    {
        var lines = Unfold(IcsWriter.Write(CalDavTestClient.Event() with { Title = "Kündigung: A, B; C\\D\r\nE\tF" }, CalDavTestClient.Berlin));

        Assert.Contains(@"SUMMARY:Kündigung: A\, B\; C\\D\nEF", lines);
        Assert.Contains(@"DESCRIPTION:Kündigung: A\, B\; C\\D\nEF", lines);
    }

    [Fact]
    public void Write_WithoutLink_HasNoUrlAndNoDescriptionOfTheEvent()
    {
        var lines = Unfold(IcsWriter.Write(CalDavTestClient.Event() with { Link = null }, CalDavTestClient.Berlin));

        Assert.DoesNotContain(lines, line => line.StartsWith("URL", StringComparison.Ordinal));
        Assert.Equal(["DESCRIPTION:Zahlung: Stadtwerke"], lines.Where(line => line.StartsWith("DESCRIPTION", StringComparison.Ordinal)));
    }

    [Fact]
    public void Write_FoldsLongLines_AtSeventyFiveOctets_WithoutSplittingACharacter()
    {
        var title = "Kündigung: " + string.Concat(Enumerable.Repeat("Äöü📅ß ", 30));

        var ics = IcsWriter.Write(CalDavTestClient.Event() with { Title = title }, CalDavTestClient.Berlin);

        // The strict encoding throws on half a character (a lone surrogate) at the end or start of a line.
        var strict = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        var physical = ics.Split("\r\n");
        Assert.All(physical, line => Assert.InRange(strict.GetByteCount(line), 0, IcsWriter.MaxLineOctets));
        Assert.Contains(physical, line => line.StartsWith(' '));
        Assert.Contains("SUMMARY:" + title.TrimEnd(), Unfold(ics).Select(line => line.TrimEnd()));
    }

    [Fact]
    public void Write_EndsEveryLineWithCrLf_AndIsTheSameForTheSameEvent()
    {
        var ics = IcsWriter.Write(CalDavTestClient.Event(), CalDavTestClient.Berlin);

        Assert.EndsWith("END:VCALENDAR\r\n", ics, StringComparison.Ordinal);
        Assert.Equal(ics.Count(character => character == '\n'), ics.Split("\r\n").Length - 1);
        Assert.Equal(ics, IcsWriter.Write(CalDavTestClient.Event(), CalDavTestClient.Berlin));
        Assert.NotEqual(ics, IcsWriter.Write(CalDavTestClient.Event() with { Date = new DateOnly(2026, 12, 16) }, CalDavTestClient.Berlin));
    }

    [Fact]
    public void Write_RefusesANegativeLead()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => IcsWriter.Write(CalDavTestClient.Event() with { LeadDays = -1 }, CalDavTestClient.Berlin));
    }

    [Theory]
    [InlineData(9 * 60, "PT9H")]
    [InlineData(-15 * 60, "-PT15H")]
    [InlineData(0, "PT0H")]
    [InlineData(2 * 24 * 60, "P2D")]
    [InlineData(-30, "-PT30M")]
    [InlineData(-(25 * 60 + 30), "-P1DT1H30M")]
    public void Duration_FollowsRfc5545(int minutes, string expected)
    {
        Assert.Equal(expected, IcsWriter.Duration(TimeSpan.FromMinutes(minutes)));
    }

    [Theory]
    [InlineData(-(25 * 60 + 30), "-PT25H30M")]
    [InlineData(-2 * 24 * 60, "-PT48H")]
    [InlineData(-60, "-PT1H")]
    public void Duration_WithoutDays_CountsExactHours(int minutes, string expected)
    {
        Assert.Equal(expected, IcsWriter.Duration(TimeSpan.FromMinutes(minutes), withDays: false));
    }

    [Fact]
    public void Uid_IsMadeFromTheDeadline()
    {
        Assert.Equal("11111111-1111-1111-1111-111111111111@nomorepaper", CalDavTestClient.Event().Uid);
    }

    // RFC 5545, 3.1: a line break followed by one space continues the line.
    private static List<string> Unfold(string ics) =>
        [.. ics.Replace("\r\n ", "", StringComparison.Ordinal).Split("\r\n", StringSplitOptions.RemoveEmptyEntries)];
}
