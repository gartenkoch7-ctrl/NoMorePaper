using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Calendar;
using NoMorePaper.Application.Tests.Calendar;
using NoMorePaper.Domain.Deadlines;
using Xunit;

namespace NoMorePaper.Application.Tests.Accounts;

/// <summary>
/// Removing a member with a connected iCloud calendar: its events are taken out before the account (and with it the
/// connection) goes; when that fails, the member is removed anyway and the warning says how many events stay.
/// </summary>
public sealed class RemoveMemberCalendarTests : IAsyncLifetime
{
    private readonly CalendarHarness _h = new();
    private readonly FakeAccountStore _accounts = new();
    private readonly FakeCurrentAccount _admin = new() { IsAdmin = true };
    private readonly RecordingLogger<RemoveMember> _log = new();
    private readonly RecordingLogger<DisconnectCalendar> _calendarLog = new();
    private readonly ManualTimers _timers = new();
    private readonly Guid _member = Guid.CreateVersion7();
    private Deadline _first = null!;
    private Deadline _second = null!;
    private List<string>? _callsBeforeRemoval;
    private bool? _connectedAtRemoval;

    public async ValueTask InitializeAsync()
    {
        _h.Connect(_member);
        _first = _h.Manual(_member, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        _second = _h.Manual(_member, DeadlineKind.Objection, CalendarHarness.Today.AddDays(5));
        await _h.RunAsync(_member);
        _h.Take();

        // The database deletes connection and remembered events with the account.
        _accounts.OnRemove = id =>
        {
            _callsBeforeRemoval = _h.Take();
            _connectedAtRemoval = _h.Store.Connections.ContainsKey(id);
            _h.Store.Connections.Remove(id);
            foreach (var key in _h.Store.Events.Keys.Where(key => key.Account == id).ToList())
            {
                _h.Store.Events.Remove(key);
            }
        };
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private RemoveMember Remove => new(_accounts, _h.Disconnect(_admin, _calendarLog), _h.Store, _timers, _admin, _log);

    [Fact]
    public async Task TheEvents_AreTakenOut_BeforeTheAccountGoes()
    {
        var result = await Remove.RemoveAsync(_member, Ct);

        Assert.True(result.Succeeded);
        Assert.Equal(
            new[] { $"delete {_first.Id}", $"delete {_second.Id}" }.Order(StringComparer.Ordinal),
            _callsBeforeRemoval!.Order(StringComparer.Ordinal));
        Assert.Empty(_h.Client.Events);
        Assert.False(_connectedAtRemoval);
        Assert.Equal([5919], _calendarLog.EventIds);
        Assert.Equal([5104], _log.EventIds);
    }

    [Fact]
    public async Task AConnectByTheMemberMeanwhile_IsDisconnectedToo()
    {
        var reads = 0;
        _h.Store.BeforeEvents = () =>
        {
            // Second look of the first disconnect: the member saved its calendar again (new credentials).
            if (++reads == 2)
            {
                _h.Store.Connections[_member] = _h.Connection(_member) with { Secret = [7, 7, 7] };
            }
        };

        var result = await Remove.RemoveAsync(_member, Ct);

        Assert.True(result.Succeeded);
        Assert.False(_connectedAtRemoval);
        // The first disconnect gives way to the new connection (no 5919), the second removes it.
        Assert.Equal([5919], _calendarLog.EventIds);
        Assert.Equal([5104], _log.EventIds);
    }

    [Fact]
    public async Task AMemberWhoKeepsConnecting_IsRemovedAfterAFewTries()
    {
        byte secret = 0;
        _h.Store.BeforeEvents = () => _h.Store.Connections[_member] = _h.Connection(_member) with { Secret = [++secret] };

        var result = await Remove.RemoveAsync(_member, Ct);

        Assert.True(result.Succeeded);
        Assert.Equal([5115, 5104], _log.EventIds);
        Assert.Contains("reconnected; events left in it, at most: 0", _log.Messages.First(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMemberRemovedMeanwhile_CountsAsRemoved()
    {
        var cascade = _accounts.OnRemove!;
        _accounts.OnRemove = id =>
        {
            cascade(id);
            _accounts.KnownAccount = false;
        };

        var result = await Remove.RemoveAsync(_member, Ct);

        Assert.True(result.Succeeded);
        Assert.Empty(_log.EventIds);
    }

    [Theory]
    [InlineData(CalendarProblem.Network)]
    [InlineData(CalendarProblem.Throttled)]
    public async Task ICloudOutOfReach_RemovesTheMemberAnyway_AndCountsTheEventsLeft(CalendarProblem problem)
    {
        _h.Client.FailDelete = problem;

        var result = await Remove.RemoveAsync(_member, Ct);

        Assert.True(result.Succeeded);
        Assert.Equal([nameof(IAccountStore.RemoveAsync)], _accounts.Calls);
        Assert.Equal(2, _h.Client.Events.Count);
        Assert.Empty(_h.Store.Connections);
        Assert.Equal([5115, 5104], _log.EventIds);
        Assert.Contains("unreachable; events left in it, at most: 2", _log.Messages.First(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ICloudTooSlow_RemovesTheMemberOnceTheBudgetIsSpent()
    {
        _h.Store.BeforeEvents = _timers.Expire;

        var result = await Remove.RemoveAsync(_member, Ct);

        Assert.True(result.Succeeded);
        Assert.Empty(_callsBeforeRemoval!);
        Assert.Equal([5115, 5104], _log.EventIds);
        Assert.Contains("timeout; events left in it, at most: 2", _log.Messages.First(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUnknownMember_LeavesEveryCalendarAlone()
    {
        _accounts.KnownAccount = false;

        var result = await Remove.RemoveAsync(_member, Ct);

        Assert.Equal(AccountStatus.NotFound, result.Status);
        Assert.Empty(_h.Take());
        Assert.Single(_h.Store.Connections);
        Assert.Empty(_accounts.Calls);
    }

    [Fact]
    public async Task AFailingStore_DoesNotBlockTheRemoval()
    {
        _h.Store.Broken.Add(_member);

        var result = await Remove.RemoveAsync(_member, Ct);

        Assert.True(result.Succeeded);
        Assert.Empty(_callsBeforeRemoval!);
        Assert.Equal([5115, 5104], _log.EventIds);
        // Nor can the events be counted.
        Assert.Contains($"{nameof(InvalidOperationException)}; events left in it, at most: (null)", _log.Messages.First(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARefusedPassword_IsNoFailure_TheConnectionGoesAndTheMemberToo()
    {
        _h.Client.FailDelete = CalendarProblem.Auth;

        var result = await Remove.RemoveAsync(_member, Ct);

        Assert.True(result.Succeeded);
        Assert.Equal(2, _h.Client.Events.Count);
        Assert.Equal([5921, 5919], _calendarLog.EventIds);
        Assert.Equal([5104], _log.EventIds);
    }

    [Fact]
    public async Task WithoutACalendar_OnlyTheAccountGoes()
    {
        _h.Store.Connections.Clear();

        var result = await Remove.RemoveAsync(_member, Ct);

        Assert.True(result.Succeeded);
        Assert.Empty(_callsBeforeRemoval!);
        Assert.Empty(_calendarLog.EventIds);
        Assert.Equal([5104], _log.EventIds);
    }

    [Fact]
    public async Task AnotherAccountsCalendar_StaysConnected()
    {
        var other = _h.Connect();

        await Remove.RemoveAsync(_member, Ct);

        Assert.Equal([other], _h.Store.Connections.Keys);
    }
}
