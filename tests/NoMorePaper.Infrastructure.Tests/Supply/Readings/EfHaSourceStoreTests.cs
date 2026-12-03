using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Application.Supply.Readings.HomeAssistant;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Persistence;
using NoMorePaper.Infrastructure.Supply.Readings;
using NoMorePaper.Infrastructure.Tests.Persistence;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Supply.Readings;

/// <summary>Home Assistant as a meter source in Postgres: the token bytes, the assignments and what goes with the account.</summary>
[Collection(SharedPostgres.Name)]
public sealed class EfHaSourceStoreTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset s_at = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ASource_KeepsItsTokenWhenSavedWithoutOne_AndANewOneNeedsOne()
    {
        await using var db = await Prepare("ha_store_source");
        var account = await AddAccountAsync(db);
        var store = new EfHaSourceStore(db);

        Assert.False(await store.SaveAsync(account, "http://ha.local", null, s_at, Ct));
        Assert.True(await store.SaveAsync(account, "http://ha.local", [1, 2, 3], s_at, Ct));
        Assert.True(await store.SaveAsync(account, "http://ha2.local", null, s_at.AddHours(1), Ct));

        var source = await store.GetAsync(account, Ct);
        Assert.Equal("http://ha2.local", source!.BaseAddress);
        Assert.Equal(new byte[] { 1, 2, 3 }, source.ProtectedToken);
        Assert.Equal([account], await store.ListAccountsAsync(Ct));
        Assert.False(await store.SaveAsync(Guid.CreateVersion7(), "http://ha.local", [1], s_at, Ct));
    }

    [Fact]
    public async Task Mappings_AreListedPerVisibleMeter_UpsertedAndRemoved_AndStatusIsKept()
    {
        await using var db = await Prepare("ha_store_mapping");
        var account = await AddAccountAsync(db);
        var store = new EfHaSourceStore(db);
        await store.SaveAsync(account, "http://ha.local", [1], s_at, Ct);
        var contract = await AddContractAsync(db, account);
        var scope = new ReaderScope(account, IncludePrivate: true);

        var before = Assert.Single(await store.ListMappingsAsync(account, scope, Ct));
        Assert.Equal((contract, null, HaSensorStatus.NotChecked), (before.ContractId, before.Sensor, before.Status));

        Assert.False(await store.SetMappingAsync(account, Guid.CreateVersion7(), "sensor.a", scope, Ct));
        Assert.True(await store.SetMappingAsync(account, contract, "sensor.power_meter", scope, Ct));
        Assert.True(await store.SetMappingAsync(account, contract, "sensor.other_meter", scope, Ct));
        await store.RecordStatusAsync(contract, HaSensorStatus.Rejected, s_at, Ct);

        var after = Assert.Single(await store.ListMappingsAsync(account, scope, Ct));
        Assert.Equal(("sensor.other_meter", HaSensorStatus.Rejected, s_at), (after.Sensor, after.Status, after.CheckedAt));
        Assert.Equal(Unit.KilowattHour, after.Unit);

        // Another account's list does not show this account's assignment.
        var other = await AddAccountAsync(db);
        Assert.Null(Assert.Single(await store.ListMappingsAsync(other, new ReaderScope(other, true), Ct)).Sensor);

        // A meter assigned by one member cannot be taken over silently: that would stop the first member's fetch.
        Assert.False(await store.SetMappingAsync(other, contract, "sensor.stolen", new ReaderScope(other, true), Ct));
        Assert.Equal("sensor.other_meter", Assert.Single(await store.ListMappingsAsync(account, scope, Ct)).Sensor);

        Assert.True(await store.SetMappingAsync(account, contract, null, scope, Ct));
        Assert.Null(Assert.Single(await store.ListMappingsAsync(account, scope, Ct)).Sensor);
    }

    [Fact]
    public async Task AnAssignmentTheDatabaseRefuses_IsAnswered_NotThrown()
    {
        // As when two members assign the meter at once or the account is gone: the key or the foreign key refuses the insert.
        await using var db = await Prepare("ha_store_mapping_refused");
        var contract = await AddContractAsync(db, await AddAccountAsync(db));
        var goneAccount = Guid.CreateVersion7();

        Assert.False(await new EfHaSourceStore(db).SetMappingAsync(goneAccount, contract, "sensor.a", new ReaderScope(goneAccount, true), Ct));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task RemovingTheSource_RemovesItsAssignments_AndTheAccountTakesTheSourceWithIt()
    {
        await using var db = await Prepare("ha_store_delete");
        var account = await AddAccountAsync(db);
        var store = new EfHaSourceStore(db);
        await store.SaveAsync(account, "http://ha.local", [1], s_at, Ct);
        var contract = await AddContractAsync(db, account);
        var scope = new ReaderScope(account, IncludePrivate: true);
        await store.SetMappingAsync(account, contract, "sensor.power_meter", scope, Ct);

        Assert.True(await store.DeleteAsync(account, Ct));
        Assert.False(await store.DeleteAsync(account, Ct));
        Assert.Null(Assert.Single(await store.ListMappingsAsync(account, scope, Ct)).Sensor);

        await store.SaveAsync(account, "http://ha.local", [1], s_at, Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM users WHERE id = {account}", Ct);
        Assert.Null(await store.GetAsync(account, Ct));
    }

    private async Task<AppDbContext> Prepare(string database)
    {
        var db = postgres.CreateContext(database);
        await new DatabaseMigrator(db, TimeProvider.System, NullLogger<DatabaseMigrator>.Instance).MigrateAsync(Ct);
        return db;
    }

    private static async Task<Guid> AddAccountAsync(AppDbContext db)
    {
        var account = Guid.CreateVersion7();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO users (id, display_name, is_admin, email_confirmed, phone_number_confirmed, two_factor_enabled, lockout_enabled, access_failed_count)
            VALUES ({account}, 'x', false, false, false, false, true, 0)
            """,
            Ct);
        return account;
    }

    private static async Task<Guid> AddContractAsync(AppDbContext db, Guid owner)
    {
        var contract = UtilityContract.Create(owner, false, Commodity.Electricity, "Stadtwerke", null, s_at);
        db.AddRange(contract, Meter.Create(contract.Id, Commodity.Electricity, Unit.KilowattHour, null, null, s_at));
        await db.SaveChangesAsync(Ct);
        db.ChangeTracker.Clear();
        return contract.Id;
    }
}
