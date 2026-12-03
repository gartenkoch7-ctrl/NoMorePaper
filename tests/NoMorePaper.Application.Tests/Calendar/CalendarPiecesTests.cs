using System.Text;
using NoMorePaper.Application.Calendar;
using NoMorePaper.Application.Security;
using Xunit;

namespace NoMorePaper.Application.Tests.Calendar;

/// <summary>The pure parts of the sync: the hash of an event, the stored secret, the problem words and the plan.</summary>
public sealed class CalendarPiecesTests
{
    private static readonly CalendarEvent s_event = new(
        Guid.Parse("01938a5e-0000-7000-8000-000000000001"), "Zahlung: Stadtwerke", new Uri("https://nmp.example.ts.net/dokumente/1"),
        new DateOnly(2026, 12, 15), null, 3, new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void TheHash_IsStable_AndChangesWithEverythingShown()
    {
        var hash = CalendarEventHash.Of(s_event);

        Assert.Matches("^[0-9a-f]{64}$", hash);
        Assert.Equal(hash, CalendarEventHash.Of(s_event with { }));
        Assert.All(
            new[]
            {
                s_event with { Title = "Zahlung" },
                s_event with { Link = null },
                s_event with { Date = s_event.Date.AddDays(1) },
                s_event with { Time = new TimeOnly(9, 0) },
                s_event with { LeadDays = 4 },
                s_event with { Stamp = s_event.Stamp.AddSeconds(1) },
            },
            changed => Assert.NotEqual(hash, CalendarEventHash.Of(changed)));
        Assert.NotEqual(CalendarEventHash.Of(s_event, "Europe/Berlin"), CalendarEventHash.Of(s_event, "America/New_York"));
    }

    [Fact]
    public void TheSecret_HoldsAppleIdAndPasswordTogether_AndOnlyForItsPurpose()
    {
        var secrets = new PlainSecrets();
        var calendar = new CalendarSecrets(secrets);
        var stored = calendar.Protect(CalendarHarness.Credentials);

        Assert.StartsWith(SecretPurposes.CalendarPassword + "|", Encoding.UTF8.GetString(stored), StringComparison.Ordinal);
        Assert.Equal(CalendarHarness.Credentials, calendar.Read(stored));
        Assert.Throws<SecretUnreadableException>(() => calendar.Read(secrets.Protect(SecretPurposes.MailPassword, "x")));
        Assert.Throws<SecretUnreadableException>(() => calendar.Read(secrets.Protect(SecretPurposes.CalendarPassword, "{nope")));
        Assert.Throws<SecretUnreadableException>(() => calendar.Read(secrets.Protect(SecretPurposes.CalendarPassword, "{\"AppleId\":\"a\"}")));
        Assert.Equal(nameof(CalendarCredentials), CalendarHarness.Credentials.ToString());
    }

    [Theory]
    [InlineData(CalendarProblem.Auth, CalendarSyncStatus.AuthFailed, "auth", "auth")]
    [InlineData(CalendarProblem.Throttled, CalendarSyncStatus.Throttled, "throttled", "throttled")]
    [InlineData(CalendarProblem.Network, CalendarSyncStatus.Failing, "network", "network")]
    [InlineData(CalendarProblem.Protocol, CalendarSyncStatus.Failing, "protocol", "protocol")]
    [InlineData(CalendarProblem.Refused, CalendarSyncStatus.Failing, "refused", "protocol")]
    [InlineData(CalendarProblem.NoCalendar, CalendarSyncStatus.Failing, "no-calendar", "protocol")]
    [InlineData(CalendarProblem.Conflict, CalendarSyncStatus.Failing, "conflict", "protocol")]
    public void EveryProblem_HasItsStatusWordAndMetricClass(CalendarProblem problem, CalendarSyncStatus status, string word, string metric)
    {
        Assert.Equal((status, word, metric), (CalendarProblems.StatusAfter(problem), CalendarProblems.Word(problem), CalendarProblems.MetricClass(problem)));
        Assert.True(word.Length <= 32);
    }

    [Fact]
    public void ThePlan_ComparesByPath_WritesEachDeadlineOnce_AndTrustsAMissingVersion()
    {
        var hash = CalendarEventHash.Of(s_event);
        var written = new SyncedCalendarEvent(s_event.DeadlineId, new Uri("https://p01-caldav.icloud.com/1/calendars/n/ev%20one.ics"), null, hash);
        var remote = new RemoteCalendarEvent(new Uri("https://p02-caldav.icloud.com/1/calendars/n/ev one.ics"), "\"v9\"");

        var plan = CalendarSyncPlan.Make([s_event, s_event], [written], [remote]);

        Assert.Empty(plan.Writes);
        Assert.Empty(plan.Deletes);
        Assert.Equal(0, plan.Repairs);

        var changed = CalendarSyncPlan.Make([s_event with { LeadDays = 7 }], [written with { ETag = "\"v1\"" }], null);
        Assert.Equal("\"v1\"", Assert.Single(changed.Writes).Precondition.RequiredETag);
        var weak = CalendarSyncPlan.Make([s_event with { LeadDays = 7 }], [written with { ETag = "W/\"v1\"" }], null);
        Assert.Equal(CalendarPrecondition.Always, Assert.Single(weak.Writes).Precondition);

        // Remembered before it was written: missing in the calendar is no repair, it is written by its hash.
        // The same version, quoted otherwise in the list: nothing changed there.
        var quoted = CalendarSyncPlan.Make([s_event], [written with { ETag = "\"v9\"" }], [remote with { ETag = "W/v9" }]);
        Assert.Empty(quoted.Writes);

        var pending = CalendarSyncPlan.Make([s_event], [written with { ContentHash = CalendarEventHash.Pending }], []);
        Assert.Equal((CalendarPrecondition.Always, 0), (Assert.Single(pending.Writes).Precondition, pending.Repairs));
    }
}
