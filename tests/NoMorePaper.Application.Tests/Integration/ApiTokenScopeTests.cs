using NoMorePaper.Application.Integration;
using NoMorePaper.Application.Tests.Accounts;
using Xunit;

namespace NoMorePaper.Application.Tests.Integration;

/// <summary>The scope of an API token (ADR-0029): reads or writes readings, never both.</summary>
public sealed class ApiTokenScopeTests
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeApiTokenStore _store = new();
    private readonly FakeCurrentAccount _current = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ATokenReadsByDefault()
    {
        var created = await Create().CreateAsync("Home Assistant", includePrivate: false, Ct);

        Assert.Equal(ApiTokenScope.Read, created.Token!.Scope);
    }

    [Fact]
    public async Task AWritingToken_KeepsItsScope_ThroughResolve_AndNeverIncludesPrivate()
    {
        var created = await Create().CreateAsync("Zähler-Skript", includePrivate: true, Ct, ApiTokenScope.WriteReadings);

        Assert.Equal((ApiTokenScope.WriteReadings, false), (created.Token!.Scope, created.Token.IncludePrivate));
        var resolved = await new ResolveApiToken(_store, new FixedClock(s_now), new RecordingLogger<ResolveApiToken>()).ResolveAsync(created.Secret, Ct);
        Assert.Equal(ApiTokenScope.WriteReadings, resolved!.Scope);
    }

    [Fact]
    public async Task AnUnknownScope_IsRefused()
    {
        var created = await Create().CreateAsync("Kaputt", includePrivate: false, Ct, (ApiTokenScope)99);

        Assert.Equal(ApiTokenOutcome.InvalidName, created.Outcome);
        Assert.Empty(_store.Rows);
    }

    private CreateApiToken Create() =>
        new(_store, _current, new RandomApiTokenGenerator(), new FixedClock(s_now), new RecordingLogger<CreateApiToken>());
}
