using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using NoMorePaper.Contracts.Accounts;
using NoMorePaper.Server.Tests.Hosting;
using Xunit;

namespace NoMorePaper.Server.Tests.Integration;

/// <summary>
/// The API token opens <c>GET /api/v1/*</c> and nothing else; the cookie opens everything else but not v1
/// (ADR-0028). Revoking or removing the account ends the token at once.
/// </summary>
public sealed class ApiTokenAuthTests(ApiFixture api)
{
    private const string WellFormedUnknown = "nmp_ABCDEFGHIJKLMNOPQRSTUVWXYZ234567ABCDEFGHIJKLMNOPQRST";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AToken_OpensOnlyV1()
    {
        var (member, _) = await api.CreateMemberAsync("token-only-v1", Ct);
        var created = await member.CreateApiTokenAsync("Home Assistant", includePrivate: true, Ct);
        using var token = api.TokenClient(created.Secret);

        Assert.Equal(HttpStatusCode.OK, (await token.GetAsync("/api/v1/summary", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await token.GetAsync("/api/v1/deadlines", Ct)).StatusCode);
        foreach (var path in new[] { "/api/documents", "/api/auth/me", "/api/account/api-tokens", "/api/account/preferences", "/api/trash" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await token.GetAsync(path, Ct)).StatusCode);
        }

        using var upload = await token.UploadAsync("mit-schluessel.pdf", SampleFiles.Pdf(), "false", Ct);
        using var newToken = await token.PostAsJsonAsync("/api/account/api-tokens", new ApiTokenCreateDto("Noch einer", true), Ct);
        using var revoke = await token.DeleteAsync($"/api/account/api-tokens/{created.Token.Id}", Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, upload.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, newToken.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, revoke.StatusCode);
        Assert.Single((await member.GetFromJsonAsync<ApiTokenDto[]>("/api/account/api-tokens", Ct))!);
    }

    [Fact]
    public async Task TheCookie_DoesNotOpenV1_NorDoesAnythingButAValidBearerToken()
    {
        var (member, _) = await api.CreateMemberAsync("cookie-not-v1", Ct);
        var created = await member.CreateApiTokenAsync("Home Assistant", includePrivate: false, Ct);

        using var cookie = await member.GetAsync("/api/v1/summary", Ct);
        using var anonymous = await api.CreateClient().GetAsync("/api/v1/summary", Ct);
        using var unknown = await api.TokenClient(WellFormedUnknown).GetAsync("/api/v1/deadlines", Ct);
        using var malformed = await api.TokenClient("nmp_kaputt").GetAsync("/api/v1/summary", Ct);
        using var lowerCase = await api.TokenClient(created.Secret.ToLowerInvariant()).GetAsync("/api/v1/summary", Ct);
        using var basic = api.CreateClient();
        basic.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", created.Secret);
        using var wrongScheme = await basic.GetAsync("/api/v1/summary", Ct);

        foreach (var response in new[] { cookie, anonymous, unknown, malformed, lowerCase, wrongScheme })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("Bearer", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
            Assert.Equal(401, (await response.Content.ReadFromJsonAsync<ProblemBody>(Ct))!.Status);
        }

        // RFC 6750: only a presented token is called invalid.
        Assert.Null(Assert.Single(cookie.Headers.WwwAuthenticate).Parameter);
        Assert.Equal("error=\"invalid_token\"", Assert.Single(unknown.Headers.WwwAuthenticate).Parameter);
    }

    [Fact]
    public async Task ParallelCreations_StopExactlyAtTheLimit()
    {
        var (member, _) = await api.CreateMemberAsync("token-parallel", Ct);
        for (var i = 0; i < 9; i++)
        {
            await member.CreateApiTokenAsync($"Schlüssel {i}", includePrivate: false, Ct);
        }

        var answers = await Task.WhenAll(Enumerable.Range(0, 3).Select(i =>
            member.PostAsJsonAsync("/api/account/api-tokens", new ApiTokenCreateDto($"Gleichzeitig {i}", false), Ct)));

        Assert.Equal(1, answers.Count(answer => answer.StatusCode == HttpStatusCode.OK));
        Assert.Equal(2, answers.Count(answer => answer.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(10, (await member.GetFromJsonAsync<ApiTokenDto[]>("/api/account/api-tokens", Ct))!.Length);
        foreach (var answer in answers)
        {
            answer.Dispose();
        }
    }

    [Fact]
    public async Task ARevokedToken_IsRefusedAtOnce_AndOnlyItsOwnerMayRevokeIt()
    {
        var (owner, _) = await api.CreateMemberAsync("token-revoker", Ct);
        var (other, _) = await api.CreateMemberAsync("token-stranger", Ct);
        var created = await owner.CreateApiTokenAsync("Home Assistant", includePrivate: false, Ct);
        using var token = api.TokenClient(created.Secret);
        Assert.Equal(HttpStatusCode.OK, (await token.GetAsync("/api/v1/summary", Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/account/api-tokens/{created.Token.Id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await token.GetAsync("/api/v1/summary", Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/account/api-tokens/{created.Token.Id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await token.GetAsync("/api/v1/summary", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.DeleteAsync($"/api/account/api-tokens/{created.Token.Id}", Ct)).StatusCode);
        Assert.Empty((await owner.GetFromJsonAsync<ApiTokenDto[]>("/api/account/api-tokens", Ct))!);
    }

    [Fact]
    public async Task TheTokenOfARemovedMember_IsRefused()
    {
        var (member, id) = await api.CreateMemberAsync("token-removed", Ct);
        var created = await member.CreateApiTokenAsync("Home Assistant", includePrivate: true, Ct);
        using var token = api.TokenClient(created.Secret);
        Assert.Equal(HttpStatusCode.OK, (await token.GetAsync("/api/v1/deadlines", Ct)).StatusCode);

        using var removed = await api.CreateAdminClient().DeleteAsync($"/api/members/{id}", Ct);

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await token.GetAsync("/api/v1/deadlines", Ct)).StatusCode);
    }

    [Fact]
    public async Task TheList_ShowsNoSecret_TheAnswerIsNotCached_AndTheUseIsRecordedToTheHour()
    {
        var (member, _) = await api.CreateMemberAsync("token-lister", Ct);
        using var response = await member.PostAsJsonAsync("/api/account/api-tokens", new ApiTokenCreateDto("  Küche  ", false), Ct);
        var created = (await response.Content.ReadFromJsonAsync<ApiTokenCreatedDto>(Ct))!;

        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal(("Küche", false, (DateTimeOffset?)null), (created.Token.Name, created.Token.IncludePrivate, created.Token.LastUsedAt));
        Assert.StartsWith("nmp_", created.Secret, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await api.TokenClient(created.Secret).GetAsync("/api/v1/summary", Ct)).StatusCode);

        var json = await member.GetStringAsync("/api/account/api-tokens", Ct);
        var listed = Assert.Single((await member.GetFromJsonAsync<ApiTokenDto[]>("/api/account/api-tokens", Ct))!);
        Assert.DoesNotContain(created.Secret, json, StringComparison.Ordinal);
        Assert.Equal(created.Token.Id, listed.Id);
        var lastUse = Assert.NotNull(listed.LastUsedAt);
        Assert.Equal((0, 0), (lastUse.Minute, lastUse.Second));
        Assert.True(DateTimeOffset.UtcNow - lastUse < TimeSpan.FromHours(1));
    }

    [Fact]
    public async Task Names_AreChecked_AndAnAccountHasAtMostTenTokens()
    {
        var (member, _) = await api.CreateMemberAsync("token-limit", Ct);

        using var blank = await member.PostAsJsonAsync("/api/account/api-tokens", new ApiTokenCreateDto("   ", false), Ct);
        using var tooLong = await member.PostAsJsonAsync("/api/account/api-tokens", new ApiTokenCreateDto(new string('x', 61), false), Ct);
        using var empty = await member.PostAsync("/api/account/api-tokens", JsonContent.Create<ApiTokenCreateDto?>(null), Ct);
        for (var i = 0; i < 10; i++)
        {
            await member.CreateApiTokenAsync($"Schlüssel {i}", includePrivate: false, Ct);
        }

        using var eleventh = await member.PostAsJsonAsync("/api/account/api-tokens", new ApiTokenCreateDto("Elfter", false), Ct);

        foreach (var refused in new[] { blank, tooLong, empty })
        {
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(["invalid"], (await refused.Content.ReadFromJsonAsync<ProblemBody>(Ct))!.Errors!["name"]);
        }

        Assert.Equal(HttpStatusCode.Conflict, eleventh.StatusCode);
        Assert.Equal(["limit"], (await eleventh.Content.ReadFromJsonAsync<ProblemBody>(Ct))!.Errors!["name"]);
        Assert.Equal(10, (await member.GetFromJsonAsync<ApiTokenDto[]>("/api/account/api-tokens", Ct))!.Length);
    }
}
