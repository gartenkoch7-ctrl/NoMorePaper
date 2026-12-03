using NoMorePaper.Application.Calendar;
using NoMorePaper.Domain.Deadlines;
using Xunit;

namespace NoMorePaper.Application.Tests.Calendar;

/// <summary>
/// The sync when the calendar is not found: whether it asks the calendar, searches it again, takes over the same
/// calendar on another host or moves to another one, and what it keeps when the account reconnects meanwhile.
/// </summary>
public sealed class SyncCalendarSearchTests
{
    private readonly CalendarHarness _h = new();

    [Fact]
    public async Task ADeletedCalendar_IsFoundAgain_AndGetsEveryEventAtTheNextRun()
    {
        var anna = _h.Connect();
        var deadline = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        await _h.RunAsync(anna);
        var moved = new Uri("https://p01-caldav.icloud.com/123/calendars/nomorepaper-2/");
        _h.Client.FailReport = CalendarProblem.NoCalendar;
        _h.Client.Found = moved;
        _h.Clock.Now += SyncCalendar.FullSyncInterval;
        _h.Take();

        Assert.Equal(CalendarSyncOutcome.Failed, await _h.RunAsync(anna));
        Assert.Equal(["report", "discover", $"delete {deadline.Id}"], _h.Take());
        Assert.Equal((moved, CalendarSyncStatus.Failing, "no-calendar"), (_h.Connection(anna).Calendar, _h.Connection(anna).Status, _h.Connection(anna).Problem));
        Assert.Empty(_h.Store.Events);

        _h.Client.FailReport = null;
        _h.Clock.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(CalendarSyncOutcome.Synced, await _h.RunAsync(anna));
        Assert.Equal(["report", $"put new {deadline.Id}"], _h.Take());
        Assert.Equal(FakeCalendarClient.AddressOf(deadline.Id, moved), _h.Store.Events[(anna, deadline.Id)].Href);
    }

    [Fact]
    public async Task ASyncThatBreaksOffWhileSearchingTheCalendar_ShowsThatItsCalendarFails()
    {
        var anna = _h.Connect();
        _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        _h.Client.FailReport = CalendarProblem.NoCalendar;
        _h.Client.Found = new Uri("https://p01-caldav.icloud.com/123/calendars/again/");
        var reads = 0;
        _h.Store.BeforeEvents = () =>
        {
            if (++reads == 2)
            {
                throw new InvalidOperationException("Database down.");
            }
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => _h.RunAsync(anna));

        Assert.Equal((CalendarSyncStatus.Failing, CalendarProblems.Internal), (_h.Connection(anna).Status, _h.Connection(anna).Problem));
    }

    [Fact]
    public async Task AReconnectWhileSearchingTheCalendar_KeepsTheEventsOfTheOldOne()
    {
        var anna = _h.Connect();
        _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        await _h.RunAsync(anna);
        _h.Client.FailReport = CalendarProblem.NoCalendar;
        _h.Client.Found = new Uri("https://p01-caldav.icloud.com/123/calendars/again/");
        var fresh = new CalendarSecrets(_h.Secrets).Protect(CalendarHarness.Credentials with { AppPassword = "qrst-uvwx-yzab-cdef" });
        _h.Client.OnDiscover = () =>
            _h.Store.ConnectAsync(anna, FakeCalendarClient.Home, fresh, _h.Clock.Now, CancellationToken.None).GetAwaiter().GetResult();
        _h.Clock.Now += SyncCalendar.FullSyncInterval;
        _h.Take();

        Assert.Equal(CalendarSyncOutcome.Disconnected, await _h.RunAsync(anna));

        Assert.Equal(["report", "discover"], _h.Take());
        Assert.Single(_h.Client.Events);
        Assert.Single(_h.Store.Events);
        Assert.Equal(FakeCalendarClient.Home, _h.Connection(anna).Calendar);
    }

    [Fact]
    public async Task TheSameCalendarOnAnotherHost_IsTakenOver_WithoutDeletingItsEvents()
    {
        var anna = _h.Connect();
        _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        await _h.RunAsync(anna);
        var otherHost = new Uri("https://p45-caldav.icloud.com" + FakeCalendarClient.Home.AbsolutePath);
        _h.Client.FailReport = CalendarProblem.NoCalendar;
        _h.Client.Found = otherHost;
        _h.Clock.Now += SyncCalendar.FullSyncInterval;
        _h.Take();

        await _h.RunAsync(anna);

        Assert.Equal(["report", "discover"], _h.Take());
        Assert.Equal(otherHost, _h.Connection(anna).Calendar);
        var kept = Assert.Single(_h.Store.Events.Values);
        Assert.Equal(otherHost.Host, kept.Href.Host);
        Assert.StartsWith(FakeCalendarClient.Home.AbsolutePath, kept.Href.AbsolutePath, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASlowDownWhileSearchingAMissingCalendar_PausesTheSync()
    {
        var anna = _h.Connect();
        _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        _h.Client.FailReport = CalendarProblem.NoCalendar;
        _h.Client.FailDiscover = CalendarProblem.Throttled;

        Assert.Equal(CalendarSyncOutcome.Failed, await _h.RunAsync(anna));

        Assert.Equal(["report", "discover"], _h.Take());
        Assert.Equal((FakeCalendarClient.Home, CalendarSyncStatus.Throttled, "throttled"), (_h.Connection(anna).Calendar, _h.Connection(anna).Status, _h.Connection(anna).Problem));
    }

    [Fact]
    public async Task AnEventNotFound_WhileTheCalendarRefusesItsList_IsOnlySkipped()
    {
        var anna = _h.Connect();
        var missing = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(1));
        var other = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(2));
        _h.Clock.Now += TimeSpan.FromMinutes(1);
        await _h.Store.RecordAsync(_h.Connection(anna), CalendarSyncRecord.Success(_h.Clock.Now, full: true), CancellationToken.None);
        _h.Client.FailFor[missing.Id] = CalendarProblem.NoCalendar;
        _h.Client.FailReport = CalendarProblem.Refused;

        Assert.Equal(CalendarSyncOutcome.Failed, await _h.RunAsync(anna));

        Assert.Equal([$"put new {missing.Id}", "report", $"put new {other.Id}"], _h.Take());
        Assert.Equal((CalendarSyncStatus.Failing, "protocol"), (_h.Connection(anna).Status, _h.Connection(anna).Problem));
    }
}
