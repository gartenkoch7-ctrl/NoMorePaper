using NoMorePaper.Application.Calendar;
using NoMorePaper.Domain.Deadlines;
using Xunit;

namespace NoMorePaper.Application.Tests.Calendar;

/// <summary>The sync when the calendar refuses, slows down or fails (ADR-0028): what it records and when it tries again.</summary>
public sealed class SyncCalendarFailureTests
{
    private readonly CalendarHarness _h = new();

    [Fact]
    public async Task ARefusedPassword_StopsTheSync_UntilANewOneIsEntered()
    {
        var anna = _h.Connect();
        _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        _h.Client.FailPut = CalendarProblem.Auth;

        Assert.Equal(CalendarSyncOutcome.Failed, await _h.RunAsync(anna));
        Assert.Equal((CalendarSyncStatus.AuthFailed, "auth"), (_h.Connection(anna).Status, _h.Connection(anna).Problem));
        Assert.Null(_h.Connection(anna).LastSyncAt);
        _h.Take();

        _h.Client.FailPut = null;
        _h.Clock.Now += TimeSpan.FromDays(2);
        Assert.Equal(CalendarSyncOutcome.Waiting, await _h.RunAsync(anna));
        Assert.Empty(_h.Take());

        _h.Connect(anna);
        Assert.Equal(CalendarSyncOutcome.Synced, await _h.RunAsync(anna));
        Assert.Single(_h.Store.Events);
    }

    [Fact]
    public async Task ThrottlingPausesThirtyMinutes()
    {
        var anna = _h.Connect();
        _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        _h.Client.FailReport = CalendarProblem.Throttled;

        await _h.RunAsync(anna);
        Assert.Equal((CalendarSyncStatus.Throttled, "throttled"), (_h.Connection(anna).Status, _h.Connection(anna).Problem));
        _h.Client.FailReport = null;
        _h.Take();

        _h.Clock.Now += SyncCalendar.ThrottlePause - TimeSpan.FromMinutes(1);
        Assert.Equal(CalendarSyncOutcome.Waiting, await _h.RunAsync(anna));
        Assert.Empty(_h.Take());

        _h.Clock.Now += TimeSpan.FromMinutes(1);
        Assert.Equal(CalendarSyncOutcome.Synced, await _h.RunAsync(anna));
        Assert.Equal(CalendarSyncStatus.Ok, _h.Connection(anna).Status);
    }

    [Fact]
    public async Task ANetworkFailure_KeepsWhatWasDone_AndTheNextRunGoesOn()
    {
        var anna = _h.Connect();
        var first = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        await _h.RunAsync(anna);
        var second = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(4));
        first.MarkDone(anna, _h.Clock.Now);
        _h.Client.FailDelete = CalendarProblem.Network;
        _h.Take();

        _h.Clock.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(CalendarSyncOutcome.Failed, await _h.RunAsync(anna));
        Assert.Equal((CalendarSyncStatus.Failing, "network"), (_h.Connection(anna).Status, _h.Connection(anna).Problem));
        Assert.Equal([$"put new {second.Id}", $"delete {first.Id}"], _h.Take());
        Assert.Contains((anna, second.Id), _h.Store.Events.Keys);

        _h.Client.FailDelete = null;
        _h.Clock.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(CalendarSyncOutcome.Synced, await _h.RunAsync(anna));
        Assert.Equal([$"delete {first.Id}"], _h.Take());
    }

    [Fact]
    public async Task UnreadableCredentials_CountAsRefused_WithoutARequest()
    {
        var anna = _h.Connect();
        _h.Store.Connections[anna] = _h.Connection(anna) with { Secret = [1, 2, 3] };

        Assert.Equal(CalendarSyncOutcome.Failed, await _h.RunAsync(anna));

        Assert.Equal((CalendarSyncStatus.AuthFailed, CalendarProblems.Secret), (_h.Connection(anna).Status, _h.Connection(anna).Problem));
        Assert.Empty(_h.Take());
        Assert.Contains(5904, _h.Log.EventIds);
    }

    [Fact]
    public async Task AHostThatCannotWrite_IsReported_AndStillDeletes()
    {
        var anna = _h.Connect();
        var done = _h.Manual(anna, DeadlineKind.Objection, CalendarHarness.Today.AddDays(2));
        await _h.RunAsync(anna);
        done.MarkDone(anna, _h.Clock.Now);
        _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        _h.Client.HostCannotWrite = true;
        _h.Take();

        _h.Clock.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(CalendarSyncOutcome.Failed, await _h.RunAsync(anna));

        Assert.Equal([$"delete {done.Id}"], _h.Take());
        Assert.Equal((CalendarSyncStatus.Failing, CalendarProblems.Host), (_h.Connection(anna).Status, _h.Connection(anna).Problem));
        Assert.Contains(5905, _h.Log.EventIds);
        Assert.Empty(_h.Store.Events); // the new event is not remembered: it is written as new once the host can

        _h.Client.HostCannotWrite = false;
        _h.Clock.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(CalendarSyncOutcome.Synced, await _h.RunAsync(anna));
        Assert.Equal([$"put new {_h.Store.Candidates[anna][1].Deadline.Id}"], _h.Take());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ADisconnectDuringTheSync_LeavesNoEventInTheCalendar(int beforeSave)
    {
        var anna = _h.Connect();
        var deadline = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        var saves = 0;
        _h.Store.BeforeSaveEvent = () =>
        {
            if (++saves == beforeSave)
            {
                _h.Store.DisconnectAsync(anna, CancellationToken.None).GetAwaiter().GetResult();
            }
        };

        Assert.Equal(CalendarSyncOutcome.Disconnected, await _h.RunAsync(anna));

        // Before the event is remembered nothing is written; after it is written, it is taken out again.
        Assert.Equal(beforeSave == 1 ? ["report"] : ["report", $"put new {deadline.Id}", $"delete {deadline.Id}"], _h.Take());
        Assert.Empty(_h.Client.Events);
        Assert.Empty(_h.Store.Events);
    }

    [Fact]
    public async Task ADisconnectWhileAChangeIsWritten_TakesTheChangedEventOut()
    {
        var anna = _h.Connect();
        var deadline = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        await _h.RunAsync(anna);
        deadline.Change(DeadlineKind.Payment, CalendarHarness.Today.AddDays(4), null, "Frist", _h.Clock.Now);
        _h.Store.BeforeSaveEvent = () => _h.Store.DisconnectAsync(anna, CancellationToken.None).GetAwaiter().GetResult();
        _h.Take();

        _h.Clock.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(CalendarSyncOutcome.Disconnected, await _h.RunAsync(anna));

        Assert.Equal([$"put match {deadline.Id}", $"delete {deadline.Id}"], _h.Take());
        Assert.Empty(_h.Client.Events);
    }

    [Fact]
    public async Task AConflictAfterADisconnect_IsNotWrittenOver()
    {
        var anna = _h.Connect();
        var deadline = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        await _h.RunAsync(anna);
        deadline.Change(DeadlineKind.Payment, CalendarHarness.Today.AddDays(4), null, "Frist", _h.Clock.Now);
        _h.Client.Events.Clear(); // taken out by the disconnect
        _h.Client.OnPut = () => _h.Store.DisconnectAsync(anna, CancellationToken.None).GetAwaiter().GetResult();
        _h.Take();

        _h.Clock.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(CalendarSyncOutcome.Disconnected, await _h.RunAsync(anna));

        Assert.Equal([$"put match {deadline.Id}"], _h.Take());
        Assert.Empty(_h.Client.Events);
    }

    [Fact]
    public async Task SyncAll_GoesOnAfterAnAccountThatBrokeOff()
    {
        var anna = _h.Connect();
        var broken = Guid.CreateVersion7();
        _h.Store.Broken.Add(broken);
        var refused = _h.Connect();
        _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        _h.Manual(refused, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        _h.Store.Connections[refused] = _h.Connection(refused) with { Status = CalendarSyncStatus.AuthFailed };

        var (synced, failed) = await _h.All.SyncAllAsync(CancellationToken.None);

        Assert.Equal((1, 1), (synced, failed));
        Assert.Contains((anna, _h.Store.Candidates[anna][0].Deadline.Id), _h.Store.Events.Keys);
        Assert.Equal([5910, 5909], _h.AllLog.EventIds);
        Assert.Equal(CalendarSyncStatus.AuthFailed, _h.Connection(refused).Status);
    }

    [Fact]
    public async Task AnAccountWhoseSyncBreaksOff_ShowsThatItsCalendarFails()
    {
        var anna = _h.Connect();
        _h.Store.Candidates[anna] = [new CalendarCandidate(null!, null)]; // data the sync cannot handle

        var (synced, failed) = await _h.All.SyncAllAsync(CancellationToken.None);

        Assert.Equal((0, 1), (synced, failed));
        Assert.Equal((CalendarSyncStatus.Failing, CalendarProblems.Internal), (_h.Connection(anna).Status, _h.Connection(anna).Problem));
    }
}
