using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Persistence;
using NoMorePaper.Server.Tests.Hosting;
using Xunit;

namespace NoMorePaper.Server.Tests.Contracts;

/// <summary>
/// <c>POST /api/contracts/{id}/tariffs/{tariffId}/confirm</c>, <c>.../readings/{readingId}/confirm</c> and
/// <c>.../price-alerts/{alertId}/dismiss</c>: only the owner, 404 for a hidden contract or a value of another one (M6 review).
/// </summary>
public sealed class ContractReviewApiTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheOwner_ChecksTariffAndReading_AndHidesTheHint_OnlyOnTheContractsOwnValues()
    {
        var (owner, _) = await api.CreateMemberAsync("cvals-owner", Ct);
        var seeded = await SeedAsync(owner, "Prüfung A");
        var another = (await owner.CreateContractAsync(ContractSeed.Save("Prüfung B"), Ct)).Contract.Id;

        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsync($"/api/contracts/{another}/tariffs/{seeded.Tariff}/confirm", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsync($"/api/contracts/{another}/readings/{seeded.Reading}/confirm", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsync($"/api/contracts/{another}/price-alerts/{seeded.Alert}/dismiss", null, Ct)).StatusCode);
        Assert.Equal((true, true), await NeedsReviewAsync(seeded));

        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"/api/contracts/{seeded.Contract}/tariffs/{seeded.Tariff}/confirm", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"/api/contracts/{seeded.Contract}/readings/{seeded.Reading}/confirm", null, Ct)).StatusCode);
        Assert.Equal((false, false), await NeedsReviewAsync(seeded));

        Assert.NotNull((await owner.GetFromJsonAsync<ContractDetailDto>($"/api/contracts/{seeded.Contract}", Ct))!.PriceAlert);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"/api/contracts/{seeded.Contract}/price-alerts/{seeded.Alert}/dismiss", null, Ct)).StatusCode);
        Assert.Null((await owner.GetFromJsonAsync<ContractDetailDto>($"/api/contracts/{seeded.Contract}", Ct))!.PriceAlert);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsync($"/api/contracts/{seeded.Contract}/price-alerts/{Guid.NewGuid()}/dismiss", null, Ct)).StatusCode);
    }

    [Fact]
    public async Task AnotherAccount_SeesASharedContractAsForbidden_AndAPrivateOneAsNotFound()
    {
        var (owner, _) = await api.CreateMemberAsync("cvals-owner2", Ct);
        var (other, _) = await api.CreateMemberAsync("cvals-other", Ct);
        var shared = await SeedAsync(owner, "Geteilt");
        var secret = await SeedAsync(owner, "Geheim", isPrivate: true);

        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsync($"/api/contracts/{shared.Contract}/tariffs/{shared.Tariff}/confirm", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsync($"/api/contracts/{shared.Contract}/price-alerts/{shared.Alert}/dismiss", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/contracts/{secret.Contract}/readings/{secret.Reading}/confirm", null, Ct)).StatusCode);
        Assert.Equal((true, true), await NeedsReviewAsync(shared));
    }

    private async Task<(bool Tariff, bool Reading)> NeedsReviewAsync(Seeded seeded)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (
            (await db.Tariffs.AsNoTracking().SingleAsync(tariff => tariff.Id == seeded.Tariff, Ct)).NeedsReview,
            (await db.Readings.AsNoTracking().SingleAsync(reading => reading.Id == seeded.Reading, Ct)).NeedsReview);
    }

    // What the recognition leaves on a contract: an unchecked tariff and bill value and a price hint of the letter.
    private async Task<Seeded> SeedAsync(HttpClient owner, string provider, bool isPrivate = false)
    {
        var contract = (await owner.CreateContractAsync(ContractSeed.Save(provider) with { IsPrivate = isPrivate }, Ct)).Contract.Id;
        var document = await owner.UploadPdfAsync("rechnung.pdf", isPrivate, Ct);
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var at = DateTimeOffset.UtcNow;
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var meter = await db.Meters.SingleAsync(found => found.ContractId == contract, Ct);
        var prices = new TariffPrices(new PriceComponent(0.30m, PriceBasis.PerUnit), new PriceComponent(12m, PriceBasis.PerMonth), "EUR", true, 0.19m);
        var tariff = Tariff.Create(contract, Commodity.Electricity, day, null, Unit.KilowattHour, prices, null, document, at);
        var reading = Reading.Record(meter.Id, day, 100m, ReadingSource.Invoice, document, at);
        var alert = Guid.CreateVersion7();
        db.AddRange(tariff, reading);
        await db.SaveChangesAsync(Ct);
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO contract_price_alerts (id, contract_id, document_id, effective_from, currency, created_at) VALUES ({alert}, {contract}, {document}, {day}, 'EUR', {at})", Ct);
        return new Seeded(contract, tariff.Id, reading.Id, alert);
    }

    private sealed record Seeded(Guid Contract, Guid Tariff, Guid Reading, Guid Alert);
}
