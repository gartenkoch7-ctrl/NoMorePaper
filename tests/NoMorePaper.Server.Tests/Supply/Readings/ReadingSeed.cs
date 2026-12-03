using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Contracts.Accounts;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Persistence;
using NoMorePaper.Server.Tests.Hosting;
using Xunit;

namespace NoMorePaper.Server.Tests.Supply.Readings;

/// <summary>Plays the contract pages' part in the database (they belong to another track): a contract with its meter.</summary>
internal static class ReadingSeed
{
    /// <returns>The ids of an active electricity contract of the owner and of its meter.</returns>
    public static async Task<(Guid ContractId, Guid MeterId)> AddContractAsync(this ApiFixture api, Guid ownerId, bool isPrivate = false)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var contract = UtilityContract.Create(ownerId, isPrivate, Commodity.Electricity, "Stadtwerke Beispielstadt", "V-1", DateTimeOffset.UtcNow);
        var meter = Meter.Create(contract.Id, Commodity.Electricity, Unit.KilowattHour, "1ISK0047118293", null, DateTimeOffset.UtcNow);
        db.Contracts.Add(contract);
        db.Meters.Add(meter);
        await db.SaveChangesAsync();
        return (contract.Id, meter.Id);
    }

    public static async Task<ApiTokenCreatedDto> CreateTokenAsync(
        this HttpClient client, string name, ApiTokenScopeDto scope, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync("/api/account/api-tokens", new ApiTokenCreateDto(name, false, scope), cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiTokenCreatedDto>(cancellationToken))!;
    }
}
