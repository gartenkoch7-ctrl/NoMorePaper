using NoMorePaper.Application.Calendar;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Domain.Deadlines;
using Xunit;

namespace NoMorePaper.Application.Tests.Calendar;

/// <summary>
/// Disconnecting while a sync runs: what the sync writes meanwhile is taken out too, the connection goes only once
/// nothing new is remembered, and a connect meanwhile is not undone.
/// </summary>
public sealed class DisconnectCalendarRaceTests
{
    private readonly CalendarHarness _h = new();
    private readonly FakeCurrentAccount _current = new();
    private readonly RecordingLogger<DisconnectCalendar> _log = new();
    private readonly Deadline _first;

    public DisconnectCalendarRaceTests()
    {
        _h.Connect(_current.Id);
        _first = _h.Manual(_current.Id, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        _h.Manual(_current.Id, DeadlineKind.Objection, CalendarHarness.Today.AddDays(5));
        _h.RunAsync(_current.Id).GetAwaiter().GetResult();
        _h.Take();
    }

    private DisconnectCalendar Disconnect => new(_h.Client, _h.Store, new CalendarSecrets(_h.Secrets), _current, _log);

    [Fact]
    public async Task AnEventASyncRemembersMeanwhile_IsTakenOutToo()
    {
        var late = Guid.CreateVersion7();
        OnRead(2, () => Rewrite(late));

        Assert.Equal(CalendarDisconnectOutcome.Disconnected, await Disconnect.DisconnectAsync(CancellationToken.None));

        Assert.Contains($"delete {late}", _h.Take());
        Assert.Empty(_h.Client.Events);
    }

    [Fact]
    public async Task AnEventASyncWritesAgainAfterItsDelete_IsTakenOutAgain()
    {
        OnRead(2, () => Rewrite(_first.Id));

        Assert.Equal(CalendarDisconnectOutcome.Disconnected, await Disconnect.DisconnectAsync(CancellationToken.None));

        Assert.Equal(2, _h.Take().Count(call => call == $"delete {_first.Id}"));
        Assert.Empty(_h.Client.Events);
        Assert.Empty(_h.Store.Connections);
    }

    [Fact]
    public async Task AnEventRememberedJustBeforeTheConnectionGoes_KeepsItUntilItIsTakenOut()
    {
        // The third read is the one of the disconnect itself, after the second found nothing left.
        var late = Guid.CreateVersion7();
        OnRead(3, () => Rewrite(late));

        Assert.Equal(CalendarDisconnectOutcome.Disconnected, await Disconnect.DisconnectAsync(CancellationToken.None));

        Assert.Contains($"delete {late}", _h.Take());
        Assert.Empty(_h.Client.Events);
        Assert.Empty(_h.Store.Connections);
    }

    [Fact]
    public async Task AnEventASyncWritesAgainWhileItIsTakenOut_IsNotForgotten_AndTakenOutAgain()
    {
        var once = true;
        _h.Store.BeforeForget = () =>
        {
            if (once)
            {
                once = false;
                Rewrite(_first.Id);
            }
        };

        Assert.Equal(CalendarDisconnectOutcome.Disconnected, await Disconnect.DisconnectAsync(CancellationToken.None));

        Assert.Equal(2, _h.Take().Count(call => call == $"delete {_first.Id}"));
        Assert.Empty(_h.Client.Events);
        Assert.Contains("2 events taken out, 0 left", Assert.Single(_log.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASyncThatKeepsWriting_DoesNotKeepTheConnection_AndWhatItWroteCountsAsLeft()
    {
        _h.Store.BeforeEvents = () => Rewrite(Guid.CreateVersion7());

        Assert.Equal(CalendarDisconnectOutcome.Disconnected, await Disconnect.DisconnectAsync(CancellationToken.None));

        Assert.Empty(_h.Store.Connections);
        Assert.Contains("5 events taken out, 2 left", Assert.Single(_log.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AConnectMeanwhile_IsNotUndone()
    {
        OnRead(2, () => _h.Store.Connections[_current.Id] = _h.Connection(_current.Id) with { Secret = [7, 7, 7] });

        Assert.Equal(CalendarDisconnectOutcome.NotConnected, await Disconnect.DisconnectAsync(CancellationToken.None));

        Assert.Single(_h.Store.Connections);
    }

    private void OnRead(int read, Action action)
    {
        var reads = 0;
        _h.Store.BeforeEvents = () =>
        {
            if (++reads == read)
            {
                action();
            }
        };
    }

    // What a sync does when it writes the event of a deadline (again): in the calendar and remembered, new version.
    private void Rewrite(Guid deadlineId)
    {
        var address = FakeCalendarClient.AddressOf(deadlineId);
        _h.Client.Events[address] = "\"v9\"";
        _h.Store.Events[(_current.Id, deadlineId)] = new SyncedCalendarEvent(deadlineId, address, "\"v9\"", new string('b', 64));
    }
}
