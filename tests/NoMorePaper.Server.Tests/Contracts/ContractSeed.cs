using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Persistence;
using NoMorePaper.Server.Tests.Hosting;
using Xunit;

namespace NoMorePaper.Server.Tests.Contracts;

/// <summary>Requests and database rows the contract tests start from.</summary>
internal static class ContractSeed
{
    /// <summary>An electricity contract with nothing but a provider.</summary>
    public static ContractSaveDto Save(string provider) =>
        new(CommodityDto.Electricity, provider, null, false, null, null, null, null);

    public static async Task<ContractDetailDto> CreateContractAsync(this HttpClient client, ContractSaveDto save, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync("/api/contracts", save, cancellationToken).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ContractDetailDto>(cancellationToken).ConfigureAwait(false))!;
    }

    /// <summary>Plays the Worker's part: a contract suggested by the recognition, not yet confirmed and without a meter.</summary>
    public static async Task<Guid> SuggestContractAsync(this ApiFixture api, Guid ownerId, string provider)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var contract = UtilityContract.Suggest(ownerId, isPrivate: false, Commodity.Electricity, provider, null, DateTimeOffset.UtcNow);
        db.Contracts.Add(contract);
        await db.SaveChangesAsync();
        return contract.Id;
    }
}
