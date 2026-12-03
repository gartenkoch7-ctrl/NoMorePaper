using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Persistence;
using NoMorePaper.Infrastructure.Supply.Readings;
using NoMorePaper.Infrastructure.Tests.Persistence;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Supply.Readings;

/// <summary>Meters and meter values in Postgres: who sees which meter, one value per day, and a lost race.</summary>
[Collection(SharedPostgres.Name)]
public sealed class EfReadingStoreTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset s_at = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AMeter_IsFound_OnlyByThoseWhoSeeItsContract()
    {
        var (db, owner) = await Prepare("reading_store_visible");
        await using var _ = db;
        var shared = await AddContractAsync(db, owner, isPrivate: false);
        var hidden = await AddContractAsync(db, owner, isPrivate: true);
        var suggested = await AddContractAsync(db, owner, isPrivate: false, suggested: true);
        var store = new EfReadingStore(db);
        var other = new ReaderScope(Guid.CreateVersion7(), IncludePrivate: true);
        var ownerWithout = new ReaderScope(owner, IncludePrivate: false);
        var ownerWith = new ReaderScope(owner, IncludePrivate: true);

        Assert.NotNull(await store.FindByContractAsync(shared.Contract, other, Ct));
        Assert.Null(await store.FindByContractAsync(hidden.Contract, other, Ct));
        Assert.Null(await store.FindByContractAsync(hidden.Contract, ownerWithout, Ct));
        Assert.NotNull(await store.FindByContractAsync(hidden.Contract, ownerWith, Ct));
        Assert.NotNull(await store.FindByMeterAsync(hidden.Meter, ownerWith, Ct));
        Assert.Null(await store.FindByMeterAsync(hidden.Meter, other, Ct));
        Assert.Null(await store.FindByContractAsync(suggested.Contract, ownerWith, Ct));
        Assert.Null(await store.FindByContractAsync(Guid.CreateVersion7(), ownerWith, Ct));
        var found = await store.FindByContractAsync(shared.Contract, ownerWith, Ct);
        Assert.Equal(("Stadtwerke", Commodity.Electricity, Unit.KilowattHour), (found!.Provider, found.Commodity, found.Meter.Unit));
    }

    [Fact]
    public async Task ValuesAreListedByDay_AChangedOneIsWritten_AndALostRaceReturnsFalse()
    {
        var (db, owner) = await Prepare("reading_store_race");
        await using var _ = db;
        var seeded = await AddContractAsync(db, owner, isPrivate: false);
        var store = new EfReadingStore(db);
        store.Add(Reading.Record(seeded.Meter, new DateOnly(2026, 12, 2), 100m, ReadingSource.Manual, null, s_at));
        store.Add(Reading.Record(seeded.Meter, new DateOnly(2026, 12, 1), 90m, ReadingSource.Manual, null, s_at));
        Assert.True(await store.SaveAsync(Ct));

        var listed = await store.ListAsync(seeded.Meter, Ct);
        Assert.Equal([new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2)], listed.Select(reading => reading.Day));
        listed[1].Replace(101m, ReadingSource.Manual, null, conflict: false, s_at.AddHours(1));
        Assert.True(await store.SaveAsync(Ct));
        await using (var fresh = postgres.CreateContext("reading_store_race"))
        {
            Assert.Equal(101m, (await fresh.Readings.AsNoTracking().SingleAsync(reading => reading.Day == new DateOnly(2026, 12, 2), Ct)).Value);
        }

        // A second writer stored the same day first: false, and the context is usable again.
        await using (var parallel = postgres.CreateContext("reading_store_race"))
        {
            parallel.Readings.Add(Reading.Record(seeded.Meter, new DateOnly(2026, 12, 3), 110m, ReadingSource.HomeAssistant, null, s_at));
            await parallel.SaveChangesAsync(Ct);
        }

        store.Add(Reading.Record(seeded.Meter, new DateOnly(2026, 12, 3), 111m, ReadingSource.Manual, null, s_at));
        Assert.False(await store.SaveAsync(Ct));
        var again = await store.ListAsync(seeded.Meter, Ct);
        Assert.Equal(110m, again.Single(reading => reading.Day == new DateOnly(2026, 12, 3)).Value);
    }

    private async Task<(AppDbContext Db, Guid Owner)> Prepare(string database)
    {
        var db = postgres.CreateContext(database);
        await new DatabaseMigrator(db, TimeProvider.System, NullLogger<DatabaseMigrator>.Instance).MigrateAsync(Ct);
        var owner = Guid.CreateVersion7();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO users (id, display_name, is_admin, email_confirmed, phone_number_confirmed, two_factor_enabled, lockout_enabled, access_failed_count)
            VALUES ({owner}, 'x', false, false, false, false, true, 0)
            """,
            Ct);
        return (db, owner);
    }

    private static async Task<(Guid Contract, Guid Meter)> AddContractAsync(AppDbContext db, Guid owner, bool isPrivate, bool suggested = false)
    {
        var contract = suggested
            ? UtilityContract.Suggest(owner, isPrivate, Commodity.Electricity, "Stadtwerke", null, s_at)
            : UtilityContract.Create(owner, isPrivate, Commodity.Electricity, "Stadtwerke", null, s_at);
        var meter = Meter.Create(contract.Id, Commodity.Electricity, Unit.KilowattHour, null, null, s_at);
        db.AddRange(contract, meter);
        await db.SaveChangesAsync(Ct);
        db.ChangeTracker.Clear();
        return (contract.Id, meter.Id);
    }
}
