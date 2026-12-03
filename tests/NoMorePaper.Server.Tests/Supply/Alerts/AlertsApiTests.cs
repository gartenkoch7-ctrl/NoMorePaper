using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Infrastructure.Persistence;
using NoMorePaper.Server.Tests.Contracts;
using NoMorePaper.Server.Tests.Hosting;
using Xunit;

namespace NoMorePaper.Server.Tests.Supply.Alerts;

/// <summary>
/// <c>GET /api/contracts/{id}/alerts</c> and <c>GET|PUT /api/alert-settings</c> (M6 track G): the notes follow the
/// account's own settings, a contract the account does not see answers 404, a threshold out of range 400.
/// </summary>
public sealed class AlertsApiTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task AddPriceAlertAsync(Guid contractId)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = Guid.CreateVersion7();
        var from = new DateOnly(2027, 4, 1);
        var created = DateTimeOffset.UtcNow;
        await db.Database.ExecuteSqlAsync(
            $"insert into contract_price_alerts (id, contract_id, effective_from, old_working_price, new_working_price, currency, created_at) values ({id}, {contractId}, {from}, 0.30, 0.33, 'EUR', {created})",
            Ct);
    }

    [Fact]
    public async Task Settings_StartWithTheFactoryValues_AreSavedPerAccount_AndRead()
    {
        var (anna, _) = await api.CreateMemberAsync("alerts-anna", Ct);
        var (bert, _) = await api.CreateMemberAsync("alerts-bert", Ct);
        Assert.Equal(new AlertSettingsDto(true, true, true, 3m, 25m), await anna.GetFromJsonAsync<AlertSettingsDto>("/api/alert-settings", Ct));

        var chosen = new AlertSettingsDto(false, true, false, 4.5m, 40m);
        using var put = await anna.PutAsJsonAsync("/api/alert-settings", chosen, Ct);

        Assert.Equal(HttpStatusCode.NoContent, put.StatusCode);
        Assert.Equal(chosen, await anna.GetFromJsonAsync<AlertSettingsDto>("/api/alert-settings", Ct));
        Assert.Equal(new AlertSettingsDto(true, true, true, 3m, 25m), await bert.GetFromJsonAsync<AlertSettingsDto>("/api/alert-settings", Ct));
    }

    [Theory]
    [InlineData(1, 25)]
    [InlineData(101, 25)]
    [InlineData(3, 0)]
    [InlineData(3, 501)]
    [InlineData(3, 12.5)]
    public async Task Settings_OutOfRange_Are400_AndNothingChanges(double factor, double percent)
    {
        var (member, _) = await api.CreateMemberAsync($"alerts-bad-{(int)(factor * 10)}-{(int)(percent * 10)}", Ct);

        using var put = await member.PutAsJsonAsync("/api/alert-settings", new AlertSettingsDto(false, false, false, (decimal)factor, (decimal)percent), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
        Assert.Equal(new AlertSettingsDto(true, true, true, 3m, 25m), await member.GetFromJsonAsync<AlertSettingsDto>("/api/alert-settings", Ct));
    }

    [Fact]
    public async Task Settings_NeedASignedInAccount_AndAnIncompleteBodyIs400()
    {
        using var anonymous = await api.CreateClient().GetAsync("/api/alert-settings", Ct);
        var (member, _) = await api.CreateMemberAsync("alerts-body", Ct);

        using var empty = await member.PutAsync("/api/alert-settings", new StringContent("{}", System.Text.Encoding.UTF8, "application/json"), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    [Fact]
    public async Task Alerts_ShowAnAnnouncedPriceIncrease_UntilTheAccountSwitchesItOff()
    {
        var (member, _) = await api.CreateMemberAsync("alerts-price", Ct);
        var contract = await member.CreateContractAsync(ContractSeed.Save("Stadtwerke Beispiel"), Ct);
        await AddPriceAlertAsync(contract.Contract.Id);

        var shown = await member.GetFromJsonAsync<List<ContractAlertDto>>($"/api/contracts/{contract.Contract.Id}/alerts", Ct);
        await member.PutAsJsonAsync("/api/alert-settings", new AlertSettingsDto(false, true, true, 3m, 25m), Ct);
        var hidden = await member.GetFromJsonAsync<List<ContractAlertDto>>($"/api/contracts/{contract.Contract.Id}/alerts", Ct);

        var alert = Assert.Single(shown!, found => found.Kind == ContractAlertKindDto.PriceIncrease);
        Assert.Equal((new DateOnly(2027, 4, 1), 0.33m, 0.30m, 0.1m, "EUR"), (alert.Day, alert.Value, alert.Reference, alert.Ratio, alert.Currency));
        Assert.DoesNotContain(hidden!, found => found.Kind == ContractAlertKindDto.PriceIncrease);
    }

    [Fact]
    public async Task Alerts_OfAnUnknownContract_OrAnotherAccountsPrivateOne_Are404()
    {
        var (owner, _) = await api.CreateMemberAsync("alerts-owner", Ct);
        var (other, _) = await api.CreateMemberAsync("alerts-other", Ct);
        var secret = await owner.CreateContractAsync(ContractSeed.Save("Geheim") with { IsPrivate = true }, Ct);

        using var foreign = await other.GetAsync($"/api/contracts/{secret.Contract.Id}/alerts", Ct);
        using var unknown = await owner.GetAsync($"/api/contracts/{Guid.CreateVersion7()}/alerts", Ct);
        using var own = await owner.GetAsync($"/api/contracts/{secret.Contract.Id}/alerts", Ct);

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
    }
}
