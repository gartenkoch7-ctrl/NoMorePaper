using NoMorePaper.Application.Calendar;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Domain.Deadlines;
using Xunit;

namespace NoMorePaper.Application.Tests.Calendar;

/// <summary>Disconnecting a calendar: the events go first, then the connection; iCloud out of reach keeps both.</summary>
public sealed class DisconnectCalendarTests
{
    private readonly CalendarHarness _h = new();
    private readonly FakeCurrentAccount _current = new();
    private readonly RecordingLogger<DisconnectCalendar> _log = new();
    private readonly Deadline _first;
    private readonly Deadline _second;

    public DisconnectCalendarTests()
    {
        _h.Connect(_current.Id);
        _first = _h.Manual(_current.Id, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        _second = _h.Manual(_current.Id, DeadlineKind.Objection, CalendarHarness.Today.AddDays(5));
        _h.RunAsync(_current.Id).GetAwaiter().GetResult();
        _h.Take();
    }

    private DisconnectCalendar Disconnect => new(_h.Client, _h.Store, new CalendarSecrets(_h.Secrets), _current, _log);

    [Fact]
    public async Task TheEvents_AreTakenOut_ThenTheConnectionIsRemoved()
    {
        Assert.Equal(CalendarDisconnectOutcome.Disconnected, await Disconnect.DisconnectAsync(CancellationToken.None));

        Assert.Equal(new[] { $"delete {_first.Id}", $"delete {_second.Id}" }.Order(StringComparer.Ordinal), _h.Take().Order(StringComparer.Ordinal));
        Assert.Empty(_h.Client.Events);
        Assert.Empty(_h.Store.Connections);
        Assert.Empty(_h.Store.Events);
        Assert.Equal([5919], _log.EventIds);
    }

    [Theory]
    [InlineData(CalendarProblem.Network)]
    [InlineData(CalendarProblem.Throttled)]
    public async Task ICloudOutOfReach_KeepsTheConnection_SoTheEventsCanStillBeTakenOut(CalendarProblem problem)
    {
        _h.Client.FailDelete = problem;

        Assert.Equal(CalendarDisconnectOutcome.Unreachable, await Disconnect.DisconnectAsync(CancellationToken.None));

        Assert.Single(_h.Store.Connections);
        Assert.Equal(2, _h.Store.Events.Count);
        Assert.Equal(2, _h.Client.Events.Count);
        Assert.Equal([5920], _log.EventIds);
    }

    [Fact]
    public async Task ICloudGoneHalfway_KeepsEveryEventRemembered_SoTheSyncDoesNotWriteThemAgain()
    {
        _h.Client.FailFor[_second.Id] = CalendarProblem.Network;

        Assert.Equal(CalendarDisconnectOutcome.Unreachable, await Disconnect.DisconnectAsync(CancellationToken.None));

        Assert.Equal(2, _h.Store.Events.Count);
        Assert.Single(_h.Store.Connections);
    }

    [Fact]
    public async Task AnEventTheCalendarRefuses_StaysThere_AndTheConnectionGoes()
    {
        _h.Client.FailFor[_first.Id] = CalendarProblem.Refused;

        Assert.Equal(CalendarDisconnectOutcome.Disconnected, await Disconnect.DisconnectAsync(CancellationToken.None));

        Assert.Single(_h.Client.Events);
        Assert.Empty(_h.Store.Connections);
        Assert.Equal([5921, 5919], _log.EventIds);
    }

    [Fact]
    public async Task ARefusedPassword_StopsTheDeletes_AndTheConnectionGoes()
    {
        _h.Client.FailDelete = CalendarProblem.Auth;

        Assert.Equal(CalendarDisconnectOutcome.Disconnected, await Disconnect.DisconnectAsync(CancellationToken.None));

        Assert.Single(_h.Take());
        Assert.Equal(2, _h.Client.Events.Count);
        Assert.Empty(_h.Store.Connections);
    }

    [Fact]
    public async Task UnreadableCredentials_DeleteNothing_AndTheConnectionGoes()
    {
        _h.Store.Connections[_current.Id] = _h.Connection(_current.Id) with { Secret = [1, 2, 3] };

        Assert.Equal(CalendarDisconnectOutcome.Disconnected, await Disconnect.DisconnectAsync(CancellationToken.None));

        Assert.Empty(_h.Take());
        Assert.Empty(_h.Store.Connections);
        Assert.Equal([5921, 5919], _log.EventIds);
    }

    [Fact]
    public async Task APendingEvent_IsTakenOut_ButNotCounted()
    {
        var pending = Guid.CreateVersion7();
        _h.Store.Events[(_current.Id, pending)] = new SyncedCalendarEvent(pending, FakeCalendarClient.AddressOf(pending), null, CalendarEventHash.Pending);

        Assert.Equal(CalendarDisconnectOutcome.Disconnected, await Disconnect.DisconnectAsync(CancellationToken.None));

        Assert.Contains($"delete {pending}", _h.Take());
        Assert.Contains("2 events taken out, 0 left", Assert.Single(_log.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithoutAConnection_OrAnAccount_NothingHappens()
    {
        _h.Store.Connections.Clear();
        Assert.Equal(CalendarDisconnectOutcome.NotConnected, await Disconnect.DisconnectAsync(CancellationToken.None));

        _current.Exists = false;
        Assert.Equal(CalendarDisconnectOutcome.AccountGone, await Disconnect.DisconnectAsync(CancellationToken.None));
        Assert.Empty(_h.Take());
    }
}
