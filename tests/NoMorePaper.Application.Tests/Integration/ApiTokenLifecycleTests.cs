using NoMorePaper.Application.Integration;
using NoMorePaper.Application.Tests.Accounts;
using Xunit;

namespace NoMorePaper.Application.Tests.Integration;

/// <summary>Creating, listing, revoking and resolving API tokens (ADR-0028).</summary>
public sealed class ApiTokenLifecycleTests
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 2, 10, 17, 3, TimeSpan.Zero);

    private readonly FakeApiTokenStore _store = new();
    private readonly FakeCurrentAccount _current = new();
    private readonly RecordingLogger<CreateApiToken> _createLog = new();
    private readonly RecordingLogger<RevokeApiToken> _revokeLog = new();
    private readonly RecordingLogger<ResolveApiToken> _resolveLog = new();
    private TimeProvider _clock = new FixedClock(s_now);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Create_ReturnsTheTokenOnce_AndStoresOnlyItsHash()
    {
        var created = await Create().CreateAsync("  Home Assistant ", includePrivate: true, Ct);

        Assert.Equal(ApiTokenOutcome.Done, created.Outcome);
        Assert.True(ApiTokenSecret.IsWellFormed(created.Secret));
        Assert.Equal(new ApiToken(created.Token!.Id, "Home Assistant", true, s_now, null), created.Token);
        var row = Assert.Single(_store.Rows);
        Assert.Equal((_current.Id, created.Token), (row.AccountId, row.Token));
        Assert.Equal(ApiTokenSecret.Hash(created.Secret!), row.Hash);
        Assert.DoesNotContain(created.Secret!, created.ToString(), StringComparison.Ordinal);
        Assert.Equal([5950], _createLog.EventIds);
        Assert.All(_createLog.Messages, message => Assert.DoesNotContain(created.Secret!, message, StringComparison.Ordinal));

        var listed = await new ListApiTokens(_store, _current).ListAsync(Ct);
        Assert.Equal([created.Token], listed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Tab\tim Namen")]
    public async Task Create_WithAnInvalidName_StoresNothing(string? name)
    {
        var created = await Create().CreateAsync(name, includePrivate: false, Ct);

        Assert.Equal((ApiTokenOutcome.InvalidName, null, null), (created.Outcome, created.Token, created.Secret));
        Assert.Empty(_store.Rows);
        Assert.Equal([5951], _createLog.EventIds);
    }

    [Fact]
    public async Task Create_StopsAtTheLimit_PerAccount()
    {
        for (var i = 0; i < ApiTokenRules.MaxPerAccount; i++)
        {
            Assert.Equal(ApiTokenOutcome.Done, (await Create().CreateAsync($"Schlüssel {i}", false, Ct)).Outcome);
        }

        var refused = await Create().CreateAsync("Einer zu viel", false, Ct);
        _current.Id = Guid.CreateVersion7();
        var otherAccount = await Create().CreateAsync("Anderes Konto", false, Ct);

        Assert.Equal(ApiTokenOutcome.LimitReached, refused.Outcome);
        Assert.Null(refused.Secret);
        Assert.Equal(ApiTokenOutcome.Done, otherAccount.Outcome);
        Assert.Equal(ApiTokenRules.MaxPerAccount + 1, _store.Rows.Count);
    }

    [Fact]
    public async Task Create_AndRevoke_ByARemovedAccount_ChangeNothing()
    {
        var kept = await Create().CreateAsync("Vorher", false, Ct);
        _current.Exists = false;

        var created = await Create().CreateAsync("Nachher", false, Ct);
        var revoked = await Revoke().RevokeAsync(kept.Token!.Id, Ct);

        _current.Exists = true;
        _store.RemovedAccounts.Add(_current.Id);
        var removedWhileSaving = await Create().CreateAsync("Währenddessen", false, Ct);

        Assert.Equal(ApiTokenOutcome.AccountGone, created.Outcome);
        Assert.Equal(ApiTokenOutcome.AccountGone, revoked);
        Assert.Equal(ApiTokenOutcome.AccountGone, removedWhileSaving.Outcome);
        Assert.Single(_store.Rows);
        Assert.Equal([5950, 5113, 5113], _createLog.EventIds);
    }

    [Fact]
    public async Task Revoke_RemovesOnlyTheAccountsOwnToken_AndItNoLongerResolves()
    {
        var mine = await Create().CreateAsync("Meiner", false, Ct);
        var owner = _current.Id;
        _current.Id = Guid.CreateVersion7();

        Assert.Equal(ApiTokenOutcome.NotFound, await Revoke().RevokeAsync(mine.Token!.Id, Ct));
        Assert.NotNull(await Resolve().ResolveAsync(mine.Secret, Ct));

        _current.Id = owner;
        Assert.Equal(ApiTokenOutcome.Done, await Revoke().RevokeAsync(mine.Token.Id, Ct));
        Assert.Null(await Resolve().ResolveAsync(mine.Secret, Ct));
        Assert.Equal(ApiTokenOutcome.NotFound, await Revoke().RevokeAsync(mine.Token.Id, Ct));
        Assert.Equal([5953, 5952, 5953], _revokeLog.EventIds);
    }

    [Fact]
    public async Task Resolve_FindsTheAccount_AndRecordsTheUseOnceAnHour()
    {
        var created = await Create().CreateAsync("Home Assistant", includePrivate: true, Ct);

        var first = await Resolve().ResolveAsync(created.Secret, Ct);
        var sameHour = await Resolve().ResolveAsync(created.Secret, Ct);
        _clock = new FixedClock(s_now.AddHours(1));
        var nextHour = await Resolve().ResolveAsync(created.Secret, Ct);

        Assert.Equal(new ApiTokenIdentity(created.Token!.Id, _current.Id, true), first);
        Assert.Equal(first, sameHour);
        Assert.Equal(first, nextHour);
        Assert.Equal(
            [(created.Token.Id, new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero)), (created.Token.Id, new DateTimeOffset(2026, 12, 2, 11, 0, 0, TimeSpan.Zero))],
            _store.RecordedUses);
        Assert.Equal([5954, 5954], _resolveLog.EventIds);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("nmp_kaputt")]
    [InlineData("nmp_ABCDEFGHIJKLMNOPQRSTUVWXYZ234567ABCDEFGHIJKLMNOPQRST")]
    public async Task Resolve_RefusesMalformedAndUnknownTokens(string? token)
    {
        await Create().CreateAsync("Home Assistant", false, Ct);

        Assert.Null(await Resolve().ResolveAsync(token, Ct));
        Assert.Empty(_store.RecordedUses);
    }

    [Fact]
    public async Task Resolve_RefusesTheTokenOfARemovedAccount()
    {
        var created = await Create().CreateAsync("Home Assistant", false, Ct);
        _store.RemovedAccounts.Add(_current.Id);

        Assert.Null(await Resolve().ResolveAsync(created.Secret, Ct));
    }

    private CreateApiToken Create() => new(_store, _current, new RandomApiTokenGenerator(), _clock, _createLog);

    private RevokeApiToken Revoke() => new(_store, _current, _revokeLog);

    private ResolveApiToken Resolve() => new(_store, _clock, _resolveLog);
}
