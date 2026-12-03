using System.Net;
using System.Net.Http.Json;
using NoMorePaper.Contracts.Accounts;
using NoMorePaper.Contracts.Integration.V1;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Server.Tests.Hosting;
using NoMorePaper.Server.Tests.Integration;
using Xunit;

namespace NoMorePaper.Server.Tests.Supply.Readings;

/// <summary>
/// <c>POST /api/v1/readings</c> (ADR-0029): the token scope decides, in both directions. One value per meter and day.
/// </summary>
public sealed class ReadingsV1Tests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task AWritingToken_StoresReadings_AndCannotReadAnything()
    {
        var (member, id) = await api.CreateMemberAsync("readings-v1-write", Ct);
        var (contractId, meterId) = await api.AddContractAsync(id);
        var created = await member.CreateTokenAsync("Zähler-Skript", ApiTokenScopeDto.WriteReadings, Ct);
        Assert.Equal(ApiTokenScopeDto.WriteReadings, created.Token.Scope);
        using var token = api.TokenClient(created.Secret);

        using var first = await token.PostAsJsonAsync("/api/v1/readings", new ReadingV1Dto(meterId, Today, 1000m), Ct);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("added", (await first.Content.ReadFromJsonAsync<ReadingResultV1Dto>(Ct))!.Outcome);

        // One value per day: the second one replaces the first.
        using var second = await token.PostAsJsonAsync("/api/v1/readings", new ReadingV1Dto(meterId, Today, 1004.5m), Ct);
        Assert.Equal("replaced", (await second.Content.ReadFromJsonAsync<ReadingResultV1Dto>(Ct))!.Outcome);

        // It reads nothing, whatever it asks for.
        foreach (var path in new[] { "/api/v1/summary", "/api/v1/deadlines", "/api/documents", "/api/auth/me" })
        {
            Assert.True((await token.GetAsync(path, Ct)).StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized, path);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await token.GetAsync("/api/v1/summary", Ct)).StatusCode);
        var readings = await member.GetFromJsonAsync<ContractReadingsDto>($"/api/readings/contracts/{contractId}", Ct);
        var row = Assert.Single(readings!.Recent);
        Assert.Equal((1004.5m, ReadingSourceDto.HomeAssistant, ReadingStatusDto.Checked), (row.Reading.Value, row.Reading.Source, row.Status));
    }

    [Fact]
    public async Task AReadingToken_CannotWrite_ButStillReads()
    {
        var (member, id) = await api.CreateMemberAsync("readings-v1-read", Ct);
        var (_, meterId) = await api.AddContractAsync(id);
        var created = await member.CreateTokenAsync("Anzeige", ApiTokenScopeDto.Read, Ct);
        using var token = api.TokenClient(created.Secret);

        using var write = await token.PostAsJsonAsync("/api/v1/readings", new ReadingV1Dto(meterId, Today, 1000m), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await token.GetAsync("/api/v1/summary", Ct)).StatusCode);
    }

    [Fact]
    public async Task TheCookie_AndNoCredentials_CannotPostToV1()
    {
        var (member, id) = await api.CreateMemberAsync("readings-v1-cookie", Ct);
        var (_, meterId) = await api.AddContractAsync(id);

        using var cookie = await member.PostAsJsonAsync("/api/v1/readings", new ReadingV1Dto(meterId, Today, 1000m), Ct);
        using var anonymous = await api.CreateClient().PostAsJsonAsync("/api/v1/readings", new ReadingV1Dto(meterId, Today, 1000m), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, cookie.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task APost_WithoutTheCrossSiteHeader_IsRefused_EvenWithAWritingToken()
    {
        var (member, id) = await api.CreateMemberAsync("readings-v1-header", Ct);
        var (_, meterId) = await api.AddContractAsync(id);
        var created = await member.CreateTokenAsync("Skript", ApiTokenScopeDto.WriteReadings, Ct);
        using var token = api.TokenClient(created.Secret);
        token.DefaultRequestHeaders.Remove("X-NoMorePaper-Request");

        using var response = await token.PostAsJsonAsync("/api/v1/readings", new ReadingV1Dto(meterId, Today, 1m), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AWeakerSourceDoesNotReplaceAValueByHand()
    {
        var (member, id) = await api.CreateMemberAsync("readings-v1-kept", Ct);
        var (contractId, meterId) = await api.AddContractAsync(id);
        using var byHand = await member.PostAsJsonAsync($"/api/readings/contracts/{contractId}", new ReadingCreateDto(Today, 5000m, FromPhoto: false), Ct);
        Assert.Equal(HttpStatusCode.OK, byHand.StatusCode);
        var created = await member.CreateTokenAsync("Skript", ApiTokenScopeDto.WriteReadings, Ct);
        using var token = api.TokenClient(created.Secret);

        using var response = await token.PostAsJsonAsync("/api/v1/readings", new ReadingV1Dto(meterId, Today, 5000.5m), Ct);

        Assert.Equal("kept", (await response.Content.ReadFromJsonAsync<ReadingResultV1Dto>(Ct))!.Outcome);
    }

    [Fact]
    public async Task AnUnknownMeter_AnotherAccountsPrivateMeter_AndBadValues_AreRefused()
    {
        var (member, id) = await api.CreateMemberAsync("readings-v1-refuse", Ct);
        var (other, otherId) = await api.CreateMemberAsync("readings-v1-other", Ct);
        var (_, privateMeter) = await api.AddContractAsync(otherId, isPrivate: true);
        var (_, ownMeter) = await api.AddContractAsync(id);
        var created = await member.CreateTokenAsync("Skript", ApiTokenScopeDto.WriteReadings, Ct);
        using var token = api.TokenClient(created.Secret);

        using var unknown = await token.PostAsJsonAsync("/api/v1/readings", new ReadingV1Dto(Guid.CreateVersion7(), Today, 1m), Ct);
        using var foreign = await token.PostAsJsonAsync("/api/v1/readings", new ReadingV1Dto(privateMeter, Today, 1m), Ct);
        using var negative = await token.PostAsJsonAsync("/api/v1/readings", new ReadingV1Dto(ownMeter, Today, -1m), Ct);
        using var future = await token.PostAsJsonAsync("/api/v1/readings", new ReadingV1Dto(ownMeter, Today.AddDays(30), 1m), Ct);

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
        other.Dispose();
    }

    [Fact]
    public async Task AWritingToken_ReachesThePrivateMetersOfItsOwnAccount()
    {
        var (member, id) = await api.CreateMemberAsync("readings-v1-private", Ct);
        var (_, meterId) = await api.AddContractAsync(id, isPrivate: true);
        var created = await member.CreateTokenAsync("Skript", ApiTokenScopeDto.WriteReadings, Ct);
        using var token = api.TokenClient(created.Secret);

        using var response = await token.PostAsJsonAsync("/api/v1/readings", new ReadingV1Dto(meterId, Today, 10m), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task TheTokenList_ShowsTheScope_AndAnOldTokenIsRead()
    {
        var (member, _) = await api.CreateMemberAsync("readings-v1-list", Ct);
        await member.CreateTokenAsync("Nur lesen", ApiTokenScopeDto.Read, Ct);
        await member.CreateTokenAsync("Schreiben", ApiTokenScopeDto.WriteReadings, Ct);
        using var legacy = await member.PostAsJsonAsync("/api/account/api-tokens", new { name = "Ohne Bereich", includePrivate = false }, Ct);
        Assert.Equal(HttpStatusCode.OK, legacy.StatusCode);

        var tokens = await member.GetFromJsonAsync<ApiTokenDto[]>("/api/account/api-tokens", Ct);

        Assert.Equal(
            [ApiTokenScopeDto.Read, ApiTokenScopeDto.WriteReadings, ApiTokenScopeDto.Read],
            tokens!.OrderBy(token => token.CreatedAt).Select(token => token.Scope));
    }
}
