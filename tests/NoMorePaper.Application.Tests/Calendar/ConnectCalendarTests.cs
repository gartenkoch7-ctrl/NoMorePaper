using NoMorePaper.Application.Calendar;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Domain.Deadlines;
using Xunit;

namespace NoMorePaper.Application.Tests.Calendar;

/// <summary>Connecting a calendar and its state in the settings: iCloud checks first, then both are stored encrypted.</summary>
public sealed class ConnectCalendarTests
{
    private readonly CalendarHarness _h = new();
    private readonly FakeCurrentAccount _current = new();
    private readonly RecordingLogger<ConnectCalendar> _log = new();

    private ConnectCalendar Connect => new(_h.Client, _h.Store, new CalendarSecrets(_h.Secrets), _current, _h.Clock, _log);

    private GetCalendarStatus Status => new(_h.Store, _current);

    [Fact]
    public async Task TheCredentials_AreTriedFirst_ThenStoredTogetherEncrypted()
    {
        var outcome = await Connect.ConnectAsync(" anna@example.com ", "abcd-efgh-ijkl-mnop", CancellationToken.None);

        Assert.Equal(CalendarConnectOutcome.Connected, outcome);
        Assert.Equal(["discover"], _h.Take());
        Assert.Equal(CalendarHarness.Credentials, _h.Client.LastCredentials);
        var connection = _h.Connection(_current.Id);
        Assert.Equal((FakeCalendarClient.Home, CalendarSyncStatus.Ok), (connection.Calendar, connection.Status));
        Assert.Equal(CalendarHarness.Credentials, new CalendarSecrets(_h.Secrets).Read(connection.Secret));
        Assert.Equal([5916], _log.EventIds);
        Assert.Equal(new CalendarState(CalendarSyncStatus.Ok, null, 0), await Status.GetAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ARefusedPassword_IsSaid_AndNothingIsStored()
    {
        _h.Client.FailDiscover = CalendarProblem.Auth;

        Assert.Equal(CalendarConnectOutcome.AuthRefused, await Connect.ConnectAsync("anna@example.com", "wrong", CancellationToken.None));

        Assert.Empty(_h.Store.Connections);
        Assert.Equal([5917], _log.EventIds);
        Assert.Null(await Status.GetAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData(CalendarProblem.Network)]
    [InlineData(CalendarProblem.Throttled)]
    [InlineData(CalendarProblem.NoCalendar)]
    [InlineData(CalendarProblem.Refused)]
    [InlineData(CalendarProblem.Protocol)]
    public async Task AnyOtherProblem_CountsAsUnreachable(CalendarProblem problem)
    {
        _h.Client.FailDiscover = problem;

        Assert.Equal(CalendarConnectOutcome.Unreachable, await Connect.ConnectAsync("anna@example.com", "abcd-efgh-ijkl-mnop", CancellationToken.None));

        Assert.Empty(_h.Store.Connections);
    }

    [Theory]
    [InlineData(CalendarConnectOutcome.InvalidAppleId, "", "abcd-efgh-ijkl-mnop")]
    [InlineData(CalendarConnectOutcome.InvalidPassword, "anna@example.com", "  ")]
    [InlineData(CalendarConnectOutcome.InvalidAppleId, null, null)]
    [InlineData(CalendarConnectOutcome.InvalidPassword, "anna@example.com", "x", 129)]
    [InlineData(CalendarConnectOutcome.InvalidAppleId, "a", "abcd-efgh-ijkl-mnop", 0, 255)]
    public async Task MissingOrTooLongValues_AreRefused_WithoutAskingICloud(
        CalendarConnectOutcome expected, string? appleId, string? password, int passwordLength = 0, int idLength = 0)
    {
        var id = idLength > 0 ? new string('a', idLength) : appleId;
        var secret = passwordLength > 0 ? new string('x', passwordLength) : password;

        Assert.Equal(expected, await Connect.ConnectAsync(id, secret, CancellationToken.None));

        Assert.Empty(_h.Take());
        Assert.Equal([5918], _log.EventIds);
    }

    [Fact]
    public async Task ARemovedAccount_ConnectsNothing()
    {
        _current.Exists = false;

        Assert.Equal(CalendarConnectOutcome.AccountGone, await Connect.ConnectAsync("anna@example.com", "abcd-efgh-ijkl-mnop", CancellationToken.None));

        Assert.Empty(_h.Take());
        Assert.Empty(_h.Store.Connections);
    }

    [Fact]
    public async Task ANewPasswordAfterARefusal_StartsTheSyncAgain_AndKeepsTheEvents()
    {
        _h.Connect(_current.Id);
        _h.Manual(_current.Id, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        await _h.RunAsync(_current.Id);
        _h.Store.Connections[_current.Id] = _h.Connection(_current.Id) with { Status = CalendarSyncStatus.AuthFailed, Problem = "auth" };

        Assert.Equal(CalendarConnectOutcome.Connected, await Connect.ConnectAsync("anna@example.com", "qrst-uvwx-yzab-cdef", CancellationToken.None));

        Assert.Equal((CalendarSyncStatus.Ok, (string?)null), (_h.Connection(_current.Id).Status, _h.Connection(_current.Id).Problem));
        Assert.Equal(1, (await Status.GetAsync(CancellationToken.None))!.EventCount);
    }

    [Fact]
    public async Task NeitherAppleIdNorPassword_ReachesTheLog()
    {
        await Connect.ConnectAsync("anna@example.com", "abcd-efgh-ijkl-mnop", CancellationToken.None);
        _h.Client.FailDiscover = CalendarProblem.Auth;
        await Connect.ConnectAsync("anna@example.com", "abcd-efgh-ijkl-mnop", CancellationToken.None);

        Assert.All(_log.Messages, message =>
        {
            Assert.DoesNotContain("anna", message, StringComparison.Ordinal);
            Assert.DoesNotContain("abcd", message, StringComparison.Ordinal);
            Assert.DoesNotContain("icloud.com", message, StringComparison.Ordinal);
        });
    }
}
