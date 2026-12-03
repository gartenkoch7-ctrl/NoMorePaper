using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Application.Cancellation;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Infrastructure.Persistence;
using NoMorePaper.Server.Tests.Hosting;
using Xunit;

namespace NoMorePaper.Server.Tests.Cancellation;

/// <summary>
/// <c>GET|PUT /api/addresses</c>: the sender and the supply point of the account, each account's own, encrypted in the
/// database (ADR-0015), and the supply point's postcode the other tracks read through <see cref="AccountAddressSettings"/>.
/// </summary>
public sealed class AddressesApiTests(ApiFixture api)
{
    private static readonly PostalAddressDto s_sender = new("Anna Geheimname", "Geheimweg 12", "12345", "Geheimstadt");
    private static readonly PostalAddressDto s_supply = new("Anna Geheimname", "Zählerstraße 3", "54321", "Lieferstadt");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task WithoutAddresses_BothAreNull_AfterSaving_EachAccountReadsItsOwn()
    {
        var (anna, _) = await api.CreateMemberAsync("addr-anna", Ct);
        var (bert, _) = await api.CreateMemberAsync("addr-bert", Ct);
        Assert.Equal(new AccountAddressesDto(null, null), await anna.GetFromJsonAsync<AccountAddressesDto>("/api/addresses", Ct));

        Assert.Equal(HttpStatusCode.NoContent, (await anna.PutAsJsonAsync("/api/addresses", new AccountAddressesDto(s_sender, s_supply), Ct)).StatusCode);

        Assert.Equal(new AccountAddressesDto(s_sender, s_supply), await anna.GetFromJsonAsync<AccountAddressesDto>("/api/addresses", Ct));
        Assert.Equal(new AccountAddressesDto(null, null), await bert.GetFromJsonAsync<AccountAddressesDto>("/api/addresses", Ct));
    }

    [Fact]
    public async Task SavingAgain_ReplacesTheAddresses_AnEmptyOneCountsAsNotSet_TwoEmptyOnesRemoveTheRow()
    {
        var (anna, id) = await api.CreateMemberAsync("addr-replace", Ct);
        await anna.PutAsJsonAsync("/api/addresses", new AccountAddressesDto(s_sender, s_supply), Ct);

        await anna.PutAsJsonAsync("/api/addresses", new AccountAddressesDto(s_sender with { City = "Neustadt" }, new PostalAddressDto(" ", "", "", "")), Ct);
        var read = (await anna.GetFromJsonAsync<AccountAddressesDto>("/api/addresses", Ct))!;
        Assert.Equal("Neustadt", read.Sender!.City);
        Assert.Null(read.SupplyPoint);
        Assert.Equal(1, await CountRowsAsync(id));

        await anna.PutAsJsonAsync("/api/addresses", new AccountAddressesDto(null, null), Ct);
        Assert.Equal(0, await CountRowsAsync(id));
    }

    [Fact]
    public async Task TheAddress_IsNeverInTheDatabaseInPlainText()
    {
        var (anna, id) = await api.CreateMemberAsync("addr-secret", Ct);
        await anna.PutAsJsonAsync("/api/addresses", new AccountAddressesDto(s_sender, s_supply), Ct);

        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var secret = await db.Database.SqlQuery<byte[]>($"select secret as \"Value\" from account_postal_addresses where account_id = {id}").SingleAsync(Ct);

        Assert.NotEmpty(secret);
        foreach (var plain in new[] { "Geheimname", "Geheimweg", "Geheimstadt", "12345", "Zählerstraße" })
        {
            Assert.DoesNotContain(plain, Encoding.UTF8.GetString(secret), StringComparison.Ordinal);
            Assert.DoesNotContain(plain, Encoding.Unicode.GetString(secret), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task TheSupplyPostalCode_IsTheSupplyPoints_ElseTheSenders_ElseNone()
    {
        var (anna, id) = await api.CreateMemberAsync("addr-code", Ct);
        Assert.Null(await PostalCodeAsync(id));

        await anna.PutAsJsonAsync("/api/addresses", new AccountAddressesDto(s_sender, null), Ct);
        Assert.Equal("12345", await PostalCodeAsync(id));

        await anna.PutAsJsonAsync("/api/addresses", new AccountAddressesDto(s_sender, s_supply), Ct);
        Assert.Equal("54321", await PostalCodeAsync(id));
    }

    [Fact]
    public async Task ATooLongValue_OrAnIncompleteBody_Is400_AndNothingChanges()
    {
        var (anna, _) = await api.CreateMemberAsync("addr-invalid", Ct);
        await anna.PutAsJsonAsync("/api/addresses", new AccountAddressesDto(s_sender, null), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, (await anna.PutAsJsonAsync("/api/addresses", new AccountAddressesDto(s_sender with { PostalCode = new string('1', 11) }, null), Ct)).StatusCode);
        foreach (var json in new[] { "null", "{\"sender\":null}", "{\"sender\":{\"name\":\"A\"},\"supplyPoint\":null}" })
        {
            using var body = new StringContent(json, Encoding.UTF8, "application/json");
            Assert.Equal(HttpStatusCode.BadRequest, (await anna.PutAsync("/api/addresses", body, Ct)).StatusCode);
        }

        Assert.Equal(s_sender, (await anna.GetFromJsonAsync<AccountAddressesDto>("/api/addresses", Ct))!.Sender);
    }

    private async Task<int> CountRowsAsync(Guid accountId)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Database.SqlQuery<int>($"select count(*)::int as \"Value\" from account_postal_addresses where account_id = {accountId}").SingleAsync(Ct);
    }

    // The use case reads the signed-in account's; here that is a stand-in for the account of a request.
    private async Task<string?> PostalCodeAsync(Guid accountId)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IAccountAddressStore>();
        return (await store.GetAsync(accountId, Ct)).SupplyPostalCode;
    }
}
