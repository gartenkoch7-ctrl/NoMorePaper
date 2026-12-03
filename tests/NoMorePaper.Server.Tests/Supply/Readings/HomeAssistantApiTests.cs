using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Application.Supply.Readings.HomeAssistant;
using NoMorePaper.Contracts.Accounts;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Server.Tests.Hosting;
using NoMorePaper.Server.Tests.Integration;
using Xunit;

namespace NoMorePaper.Server.Tests.Supply.Readings;

/// <summary>Home Assistant as a meter source (ADR-0029): settings, the token never comes back, assignment and test.</summary>
public sealed class HomeAssistantApiTests(ApiFixture api)
{
    private const string Token = "geheimes-ha-token.xyz";

    private static readonly System.Text.Json.JsonSerializerOptions s_json = new(System.Text.Json.JsonSerializerDefaults.Web);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheSourceIsSaved_TheTokenNeverReturned_AndStoredEncrypted()
    {
        var (member, _) = await Member("ha-save");

        using var save = await member.PutAsJsonAsync("/api/readings/home-assistant", new HaSourceSaveDto("http://homeassistant.local:8123/", Token), Ct);
        Assert.Equal(HttpStatusCode.NoContent, save.StatusCode);

        using var get = await member.GetAsync("/api/readings/home-assistant", Ct);
        var body = await get.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain(Token, body, StringComparison.Ordinal);
        var source = System.Text.Json.JsonSerializer.Deserialize<HaSourceDto>(body, s_json);
        Assert.Equal(("http://homeassistant.local:8123", true), (source!.Address, source.HasToken));
        Assert.Equal("no-store", get.Headers.CacheControl?.ToString());

        // The database holds ciphertext only.
        await using var scope = api.Services.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<IHaSourceStore>().GetAsync(await AccountIdAsync(member), Ct);
        Assert.DoesNotContain(Token, System.Text.Encoding.UTF8.GetString(stored!.ProtectedToken), StringComparison.Ordinal);

        // Saving again without a token keeps the stored one; a blank address is refused.
        using var keep = await member.PutAsJsonAsync("/api/readings/home-assistant", new HaSourceSaveDto("http://homeassistant.local:8123/ha", null), Ct);
        Assert.Equal(HttpStatusCode.NoContent, keep.StatusCode);

        // ... but never for another host: the stored token must not follow the address.
        using var elsewhere = await member.PutAsJsonAsync("/api/readings/home-assistant", new HaSourceSaveDto("https://ha.example.test", null), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, elsewhere.StatusCode);
        Assert.Contains("\"accessToken\"", await elsewhere.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        using var refused = await member.PutAsJsonAsync("/api/readings/home-assistant", new HaSourceSaveDto("kein-link", Token), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("\"address\"", await refused.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASensorIsAssigned_ToAContractWithAMeter_AndTheTestUsesTheStoredToken()
    {
        var fake = new FakeHaClient();
        using var app = api.WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<IHaClient>(fake)));
        var (member, accountId) = await Member("ha-test", app);
        var (contractId, _) = await api.AddContractAsync(accountId);

        using var noSource = await member.PostAsync("/api/readings/home-assistant/test", null, Ct);
        Assert.Equal(HttpStatusCode.Conflict, noSource.StatusCode);
        using var early = await member.PutAsJsonAsync($"/api/readings/home-assistant/mappings/{contractId}", new HaMappingSaveDto("sensor.power_meter"), Ct);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);

        await member.PutAsJsonAsync("/api/readings/home-assistant", new HaSourceSaveDto("http://ha.local:8123", Token), Ct);
        using var invalid = await member.PutAsJsonAsync($"/api/readings/home-assistant/mappings/{contractId}", new HaMappingSaveDto("light.kueche"), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var unknown = await member.PutAsJsonAsync($"/api/readings/home-assistant/mappings/{Guid.CreateVersion7()}", new HaMappingSaveDto("sensor.power_meter"), Ct);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        using var ok = await member.PutAsJsonAsync($"/api/readings/home-assistant/mappings/{contractId}", new HaMappingSaveDto("sensor.power_meter"), Ct);
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);

        using var test = await member.PostAsync("/api/readings/home-assistant/test", null, Ct);
        var result = await test.Content.ReadFromJsonAsync<HaTestResultDto>(Ct);
        Assert.Equal(HaSensorStatusDto.Connected, result!.Connection);
        Assert.Equal(["sensor.gas_meter", "sensor.power_meter"], result.Sensors);
        Assert.Equal(HaSensorStatusDto.Connected, Assert.Single(result.Mappings).Status);
        Assert.All(fake.TokensSeen, seen => Assert.Equal(Token, seen));

        var source = await member.GetFromJsonAsync<HaSourceDto>("/api/readings/home-assistant", Ct);
        var mapping = Assert.Single(source!.Mappings, found => found.ContractId == contractId);
        Assert.Equal(("sensor.power_meter", HaSensorStatusDto.Connected), (mapping.Sensor, mapping.Status));

        using var removed = await member.DeleteAsync("/api/readings/home-assistant", Ct);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.False((await member.GetFromJsonAsync<HaSourceDto>("/api/readings/home-assistant", Ct))!.HasToken);
    }

    [Fact]
    public async Task TheEndpoints_NeedSignIn_AndATokenOpensNone()
    {
        using var anonymous = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/readings/home-assistant", Ct)).StatusCode);

        var (member, _) = await Member("ha-closed");
        var created = await member.CreateTokenAsync("Skript", ApiTokenScopeDto.WriteReadings, Ct);
        using var token = api.TokenClient(created.Secret);
        Assert.Equal(HttpStatusCode.Unauthorized, (await token.GetAsync("/api/readings/home-assistant", Ct)).StatusCode);
    }

    private async Task<(HttpClient Client, Guid Id)> Member(string name, WebApplicationFactory<Program>? app = null)
    {
        var (created, id) = await api.CreateMemberAsync(name, Ct);
        created.Dispose();
        var (client, response) = await (app ?? api).SignInAsync(name, ApiFixtureExtensions.MemberPassword, Ct);
        response.EnsureSuccessStatusCode();
        return (client, id);
    }

    private static async Task<Guid> AccountIdAsync(HttpClient member) =>
        (await member.GetFromJsonAsync<AccountDto>("/api/auth/me", Ct))!.Id;
}
