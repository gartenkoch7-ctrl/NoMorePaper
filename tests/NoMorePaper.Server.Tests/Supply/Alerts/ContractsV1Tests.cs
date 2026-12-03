using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Contracts.Accounts;
using NoMorePaper.Contracts.Integration.V1;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Persistence;
using NoMorePaper.Server.Tests.Hosting;
using NoMorePaper.Server.Tests.Integration;
using NoMorePaper.Server.Tests.Supply.Readings;
using Xunit;

namespace NoMorePaper.Server.Tests.Supply.Alerts;

/// <summary>
/// <c>GET /api/v1/contracts</c> (M6 track G, ADR-0007): the active contracts of the token's account with current price, cost
/// of this year and the last day to cancel; only for a token that reads, private contracts only with the token's switch.
/// </summary>
public sealed class ContractsV1Tests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // The integration API counts by the host's local day, so the year of the sample is the host's.
    private static DateOnly YearStart => new(IntegrationSeed.Today.Year, 1, 1);

    private async Task<Guid> AddContractAsync(Guid ownerId, string provider, bool isPrivate, bool withPrices)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        var contract = UtilityContract.Create(ownerId, isPrivate, Commodity.Electricity, provider, null, now);
        db.Contracts.Add(contract);
        if (withPrices)
        {
            contract.SetTerm(new ContractTerm(YearStart, 12, 12), new NoticePeriod(1, NoticeUnit.Months), now);
            contract.SetCosts(new Money(100m, "EUR"), null, now);
            var prices = new TariffPrices(new PriceComponent(0.25m, PriceBasis.PerUnit), new PriceComponent(10m, PriceBasis.PerMonth), "EUR", false, 0.2m);
            db.Tariffs.Add(Tariff.Create(contract.Id, Commodity.Electricity, YearStart, null, Unit.KilowattHour, prices, null, null, now));
        }

        await db.SaveChangesAsync();
        return contract.Id;
    }

    [Fact]
    public async Task AReadingToken_SeesGrossPrice_YearCost_AndTheLastDayToCancel()
    {
        var (member, id) = await api.CreateMemberAsync("cv1-prices", Ct);
        var contractId = await AddContractAsync(id, "Stadtwerke Zebrafink", isPrivate: false, withPrices: true);
        using var token = api.TokenClient((await member.CreateApiTokenAsync("Anzeige", includePrivate: false, Ct)).Secret);

        var listed = (await token.GetFromJsonAsync<List<ContractV1Dto>>("/api/v1/contracts", Ct))!;

        var contract = Assert.Single(listed, found => found.Id == contractId);
        Assert.Equal(
            (CommodityV1Dto.Electricity, "Stadtwerke Zebrafink", 0.3m, "kWh", "EUR", 1200m, "EUR", true),
            (contract.Commodity, contract.Provider, contract.CurrentPrice, contract.PriceUnit, contract.PriceCurrency, contract.YearCost, contract.YearCostCurrency, contract.YearCostEstimated));
        Assert.NotNull(contract.CancellationDate);
        var json = await token.GetStringAsync("/api/v1/contracts", Ct);
        Assert.Contains("\"commodity\":\"Electricity\"", json, StringComparison.Ordinal);
        Assert.Contains("\"currentPrice\":0.3", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AContractWithoutPricesOrCosts_HasNullFigures()
    {
        var (member, id) = await api.CreateMemberAsync("cv1-empty", Ct);
        var contractId = await AddContractAsync(id, "Leer", isPrivate: false, withPrices: false);
        using var token = api.TokenClient((await member.CreateApiTokenAsync("Anzeige", false, Ct)).Secret);

        var contract = Assert.Single((await token.GetFromJsonAsync<List<ContractV1Dto>>("/api/v1/contracts", Ct))!, found => found.Id == contractId);

        Assert.Equal((null, null, null, null, null), (contract.CurrentPrice, contract.PriceUnit, contract.YearCost, contract.YearCostCurrency, contract.CancellationDate));
    }

    [Fact]
    public async Task PrivateContracts_AreShownOnlyWithTheTokensSwitch_AndNeverToAnotherAccount()
    {
        var (owner, ownerId) = await api.CreateMemberAsync("cv1-private", Ct);
        var (other, _) = await api.CreateMemberAsync("cv1-private-other", Ct);
        var shared = await AddContractAsync(ownerId, "Geteilt", isPrivate: false, withPrices: false);
        var secret = await AddContractAsync(ownerId, "Privat", isPrivate: true, withPrices: false);
        using var without = api.TokenClient((await owner.CreateApiTokenAsync("Ohne Privates", false, Ct)).Secret);
        using var with = api.TokenClient((await owner.CreateApiTokenAsync("Mit Privatem", true, Ct)).Secret);
        using var others = api.TokenClient((await other.CreateApiTokenAsync("Anderes Konto", true, Ct)).Secret);

        var seenWithout = (await without.GetFromJsonAsync<List<ContractV1Dto>>("/api/v1/contracts", Ct))!;
        var seenWith = (await with.GetFromJsonAsync<List<ContractV1Dto>>("/api/v1/contracts", Ct))!;
        var seenByOther = (await others.GetFromJsonAsync<List<ContractV1Dto>>("/api/v1/contracts", Ct))!;

        Assert.Contains(seenWithout, found => found.Id == shared);
        Assert.DoesNotContain(seenWithout, found => found.Id == secret);
        Assert.Contains(seenWith, found => found.Id == secret);
        Assert.Contains(seenByOther, found => found.Id == shared);
        Assert.DoesNotContain(seenByOther, found => found.Id == secret);
    }

    [Fact]
    public async Task OnlyAReadingToken_CanReadContracts_NotTheCookie_NotAWritingToken_NotAnonymous()
    {
        var (member, _) = await api.CreateMemberAsync("cv1-scope", Ct);
        using var writing = api.TokenClient((await member.CreateTokenAsync("Skript", ApiTokenScopeDto.WriteReadings, Ct)).Secret);

        using var cookie = await member.GetAsync("/api/v1/contracts", Ct);
        using var write = await writing.GetAsync("/api/v1/contracts", Ct);
        using var anonymous = await api.CreateClient().GetAsync("/api/v1/contracts", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, cookie.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }
}
