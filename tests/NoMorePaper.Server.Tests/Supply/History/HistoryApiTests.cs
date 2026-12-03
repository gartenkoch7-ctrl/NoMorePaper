using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Persistence;
using NoMorePaper.Server.Tests.Hosting;
using NoMorePaper.Server.Tests.Integration;
using Xunit;

namespace NoMorePaper.Server.Tests.Supply.History;

/// <summary>The history page's API behind the cookie: points with their change, summary, comparison, refusals, visibility.</summary>
public sealed class HistoryApiTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateOnly ThisMonth
    {
        get
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            return new DateOnly(today.Year, today.Month, 1);
        }
    }

    [Fact]
    public async Task GivesThePricesPerMonth_WithTheirChange_TheSummaryAndTheComparison()
    {
        var (member, id) = await api.CreateMemberAsync("history-prices", Ct);
        var contractId = await AddContractAsync(id, isPrivate: false, targetPrice: 0.30m);

        var history = await member.GetFromJsonAsync<UtilityHistoryDto>(
            $"/api/history/contracts/{contractId}?range=twelvemonths&view=WorkingPrice", Ct);

        Assert.NotNull(history);
        Assert.Equal((HistoryRangeDto.TwelveMonths, HistoryViewDto.WorkingPrice, HistoryStepDto.Month), (history.Range, history.View, history.Step));
        Assert.Equal((CommodityDto.Electricity, UnitDto.KilowattHour, "EUR"), (history.Commodity, history.PriceUnit, history.Currency));
        Assert.Equal([0.30m, 0.336m, 0.336m], history.Points.Select(point => point.WorkingPrice));
        Assert.Null(history.Points[0].Change);
        Assert.Equal(new HistoryChangeDto(0.12m, HistoryDirectionDto.Rose), history.Points[1].Change);
        Assert.Equal(HistoryDirectionDto.Same, history.Points[2].Change!.Direction);
        Assert.Equal(new HistoryChangeDto(0.12m, HistoryDirectionDto.Rose), history.Summary!.Change);
        Assert.Equal(0.336m, history.Comparison.Current!.WorkingPrice);
        Assert.Equal(new HistoryChangeDto(0.12m, HistoryDirectionDto.Rose), history.Comparison.AgainstTarget);
    }

    [Fact]
    public async Task WithoutRangeAndView_ItIsThreeYearsOfTheWorkingPrice()
    {
        var (member, id) = await api.CreateMemberAsync("history-default", Ct);
        var contractId = await AddContractAsync(id, isPrivate: false, targetPrice: null);

        var history = await member.GetFromJsonAsync<UtilityHistoryDto>($"/api/history/contracts/{contractId}", Ct);

        Assert.Equal((HistoryRangeDto.ThreeYears, HistoryViewDto.WorkingPrice), (history!.Range, history.View));
        Assert.Null(history.Comparison.TargetPrice);
    }

    [Fact]
    public async Task AnUnknownRangeOrView_IsAValidationProblemOnItsField()
    {
        var (member, id) = await api.CreateMemberAsync("history-refused", Ct);
        var contractId = await AddContractAsync(id, isPrivate: false, targetPrice: null);

        using var range = await member.GetAsync($"/api/history/contracts/{contractId}?range=week", Ct);
        using var view = await member.GetAsync($"/api/history/contracts/{contractId}?view=7", Ct);

        foreach (var (response, field) in new[] { (range, "range"), (view, "view") })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains($"\"{field}\"", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task APrivateContract_IsInvisibleToOtherMembers()
    {
        var (owner, ownerId) = await api.CreateMemberAsync("history-owner", Ct);
        var (other, _) = await api.CreateMemberAsync("history-other", Ct);
        var contractId = await AddContractAsync(ownerId, isPrivate: true, targetPrice: null);

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/history/contracts/{contractId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/history/contracts/{contractId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/history/contracts/{Guid.CreateVersion7()}", Ct)).StatusCode);
    }

    /// <summary>
    /// An electricity contract (the contract pages' part, another track) with 0.30 €/kWh from two months ago and
    /// 0.336 €/kWh (+12 %) from last month.
    /// </summary>
    private async Task<Guid> AddContractAsync(Guid ownerId, bool isPrivate, decimal? targetPrice)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        var contract = UtilityContract.Create(ownerId, isPrivate, Commodity.Electricity, "Stadtwerke Beispielstadt", "V-1", now);
        contract.SetCosts(null, targetPrice, now);
        db.Contracts.Add(contract);
        db.Meters.Add(Meter.Create(contract.Id, Commodity.Electricity, Unit.KilowattHour, "1ISK0047118293", null, now));
        db.Tariffs.Add(Tariff(contract.Id, ThisMonth.AddMonths(-2), ThisMonth.AddMonths(-1).AddDays(-1), 0.30m, now));
        db.Tariffs.Add(Tariff(contract.Id, ThisMonth.AddMonths(-1), null, 0.336m, now));
        await db.SaveChangesAsync();
        return contract.Id;
    }

    private static Tariff Tariff(Guid contractId, DateOnly from, DateOnly? to, decimal working, DateTimeOffset at) =>
        Domain.Supply.Tariff.Create(
            contractId, Commodity.Electricity, from, to, Unit.KilowattHour,
            new TariffPrices(new PriceComponent(working, PriceBasis.PerUnit), new PriceComponent(0.40m, PriceBasis.PerDay), "EUR", true, null),
            null, null, at);
}
