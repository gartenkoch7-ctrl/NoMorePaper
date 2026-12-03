using NoMorePaper.Application.Calendar;
using NoMorePaper.Domain.Deadlines;
using Xunit;

namespace NoMorePaper.Application.Tests.Calendar;

/// <summary>
/// The sync when single events fail, when the run ends half way, and when the account reconnects while it runs.
/// </summary>
public sealed class SyncCalendarRaceTests
{
    private readonly CalendarHarness _h = new();

    [Theory]
    [InlineData(CalendarProblem.Refused, "refused")]
    [InlineData(CalendarProblem.Protocol, "protocol")]
    [InlineData(CalendarProblem.NoCalendar, "protocol")] // 404/409 for one event while the calendar answers
    public async Task AnEventTheCalendarDoesNotTake_IsSkipped_AndTheOthersGoOn(CalendarProblem problem, string word)
    {
        var anna = _h.Connect();
        var refused = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(1));
        var closed = _h.Manual(anna, DeadlineKind.Objection, CalendarHarness.Today.AddDays(5));
        await _h.RunAsync(anna);
        var later = _h.Manual(anna, DeadlineKind.Submission, CalendarHarness.Today.AddDays(9));
        refused.Change(DeadlineKind.Payment, CalendarHarness.Today.AddDays(2), null, "Frist", _h.Clock.Now);
        closed.MarkDone(anna, _h.Clock.Now);
        _h.Client.FailFor[refused.Id] = problem;
        _h.Take();

        _h.Clock.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(CalendarSyncOutcome.Failed, await _h.RunAsync(anna));

        // A 404 on a change is first taken for an event deleted on a device; then the run checks the calendar.
        string[] probe = problem == CalendarProblem.NoCalendar ? [$"put always {refused.Id}", "report"] : [];
        Assert.Equal([$"put match {refused.Id}", .. probe, $"put new {later.Id}", $"delete {closed.Id}"], _h.Take());
        Assert.Equal((CalendarSyncStatus.Failing, word, _h.Clock.Now), (_h.Connection(anna).Status, _h.Connection(anna).Problem, _h.Connection(anna).LastSyncAt));
        Assert.Contains(5912, _h.Log.EventIds);

        _h.Client.FailFor.Clear();
        _h.Clock.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(CalendarSyncOutcome.Synced, await _h.RunAsync(anna));
        Assert.Equal([$"put match {refused.Id}"], _h.Take());
        Assert.Equal(CalendarSyncStatus.Ok, _h.Connection(anna).Status);
    }

    [Theory]
    [InlineData(CalendarProblem.Refused)]
    [InlineData(CalendarProblem.Protocol)]
    public async Task AComparisonTheCalendarDoesNotAnswer_StaysDue_AndTheEventsAreStillWritten(CalendarProblem problem)
    {
        var anna = _h.Connect();
        var deadline = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        _h.Client.FailReport = problem;

        Assert.Equal(CalendarSyncOutcome.Failed, await _h.RunAsync(anna));
        Assert.Equal(["report", $"put new {deadline.Id}"], _h.Take());
        Assert.Equal((CalendarSyncStatus.Failing, _h.Clock.Now, (DateTimeOffset?)null), (_h.Connection(anna).Status, _h.Connection(anna).LastSyncAt, _h.Connection(anna).LastFullSyncAt));

        _h.Client.FailReport = null;
        _h.Clock.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(CalendarSyncOutcome.Synced, await _h.RunAsync(anna));
        Assert.Equal(["report"], _h.Take());
    }

    [Fact]
    public async Task ARepairTheCalendarDoesNotTake_IsComparedAgainAtTheNextRun()
    {
        var anna = _h.Connect();
        var deadline = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        await _h.RunAsync(anna);
        _h.Client.Events.Clear(); // deleted on the iPhone
        _h.Client.FailFor[deadline.Id] = CalendarProblem.Refused;
        _h.Clock.Now += SyncCalendar.FullSyncInterval;
        _h.Take();

        Assert.Equal(CalendarSyncOutcome.Failed, await _h.RunAsync(anna));
        _h.Client.FailFor.Clear();
        _h.Clock.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(CalendarSyncOutcome.Synced, await _h.RunAsync(anna));

        Assert.Equal(["report", $"put always {deadline.Id}", "report", $"put always {deadline.Id}"], _h.Take());
        Assert.Single(_h.Client.Events);
    }

    [Theory]
    [InlineData(CalendarProblem.Conflict)]
    [InlineData(CalendarProblem.NoCalendar)] // 404 instead of 412
    public async Task AChangeOfAnEventDeletedOnADevice_IsWrittenAgain(CalendarProblem answer)
    {
        var anna = _h.Connect();
        var deadline = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        await _h.RunAsync(anna);
        _h.Client.Events.Clear();
        _h.Client.MatchOnMissing = answer;
        deadline.Change(DeadlineKind.Payment, CalendarHarness.Today.AddDays(4), null, "Frist", _h.Clock.Now);
        _h.Take();

        _h.Clock.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(CalendarSyncOutcome.Synced, await _h.RunAsync(anna));

        Assert.Equal([$"put match {deadline.Id}", $"put always {deadline.Id}"], _h.Take());
        Assert.Equal(CalendarSyncStatus.Ok, _h.Connection(anna).Status);
        Assert.Single(_h.Client.Events);
    }

    [Fact]
    public async Task AnotherTimeZone_WritesEveryEventAgain()
    {
        var anna = _h.Connect();
        var deadline = _h.Manual(anna, DeadlineKind.Appointment, CalendarHarness.Today.AddDays(3), time: new TimeOnly(10, 0));
        await _h.RunAsync(anna);
        _h.Take();

        _h.Client.EventFormat = "America/New_York";
        _h.Clock.Now += TimeSpan.FromMinutes(5);
        await _h.RunAsync(anna);

        Assert.Equal([$"put match {deadline.Id}"], _h.Take());
    }

    [Fact]
    public async Task AnEventWrittenButNotYetRemembered_IsStillDeletedLater()
    {
        var anna = _h.Connect();
        var deadline = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        var saves = 0;
        _h.Store.BeforeSaveEvent = () =>
        {
            // The Worker stops after the event was written, before it was remembered.
            if (++saves == 2)
            {
                throw new OperationCanceledException();
            }
        };

        await Assert.ThrowsAsync<OperationCanceledException>(() => _h.RunAsync(anna));
        Assert.Single(_h.Client.Events);
        _h.Store.BeforeSaveEvent = null;
        deadline.MarkDone(anna, _h.Clock.Now);
        _h.Take();

        _h.Clock.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(CalendarSyncOutcome.Synced, await _h.RunAsync(anna));

        Assert.Equal(["report", $"delete {deadline.Id}"], _h.Take());
        Assert.Empty(_h.Client.Events);
        Assert.Empty(_h.Store.Events);
    }

    [Fact]
    public async Task AnEventThatCannotBeTakenOutAfterADisconnect_IsReported()
    {
        var anna = _h.Connect();
        _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        var saves = 0;
        _h.Store.BeforeSaveEvent = () =>
        {
            if (++saves == 2)
            {
                _h.Store.DisconnectAsync(anna, CancellationToken.None).GetAwaiter().GetResult();
            }
        };
        _h.Client.FailDelete = CalendarProblem.Network;

        Assert.Equal(CalendarSyncOutcome.Disconnected, await _h.RunAsync(anna));

        Assert.Single(_h.Client.Events);
        Assert.Contains(5913, _h.Log.EventIds);
    }

    [Fact]
    public async Task ANewPasswordEnteredDuringARun_IsNotOverwrittenByThatRun()
    {
        var anna = _h.Connect();
        _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        _h.Client.FailPut = CalendarProblem.Auth;
        var fresh = new CalendarSecrets(_h.Secrets).Protect(CalendarHarness.Credentials with { AppPassword = "qrst-uvwx-yzab-cdef" });
        _h.Store.BeforeSaveEvent = () =>
            _h.Store.ConnectAsync(anna, FakeCalendarClient.Home, fresh, _h.Clock.Now, CancellationToken.None).GetAwaiter().GetResult();

        Assert.Equal(CalendarSyncOutcome.Disconnected, await _h.RunAsync(anna));

        Assert.Equal((CalendarSyncStatus.Ok, (string?)null), (_h.Connection(anna).Status, _h.Connection(anna).Problem));
        Assert.Equal(fresh, _h.Connection(anna).Secret);
        Assert.DoesNotContain(5903, _h.Log.EventIds);
    }

    [Fact]
    public async Task AnotherCalendarConnectedDuringARun_GetsNoEventOfTheOldOne()
    {
        var anna = _h.Connect();
        _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        var other = new Uri("https://p01-caldav.icloud.com/123/calendars/other/");
        _h.Store.BeforeSaveEvent = () =>
            _h.Store.ConnectAsync(anna, other, _h.Connection(anna).Secret, _h.Clock.Now, CancellationToken.None).GetAwaiter().GetResult();

        Assert.Equal(CalendarSyncOutcome.Disconnected, await _h.RunAsync(anna));

        Assert.Equal(["report"], _h.Take());
        Assert.Empty(_h.Store.Events);
        Assert.Equal((other, CalendarSyncStatus.Ok, (DateTimeOffset?)null), (_h.Connection(anna).Calendar, _h.Connection(anna).Status, _h.Connection(anna).LastSyncAt));
    }
}
