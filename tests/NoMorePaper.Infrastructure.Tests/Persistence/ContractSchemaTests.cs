using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Persistence;
using Npgsql;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Persistence;

/// <summary>The tables of M6 step 0 (migration <c>Contracts</c>): mapping, keys and what goes with what.</summary>
[Collection(SharedPostgres.Name)]
public sealed class ContractSchemaTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset s_at = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Migrate_FromM5_KeepsExistingTokensReadOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = postgres.CreateContext("contracts_from_m5");
        await db.GetService<IMigrator>().MigrateAsync("20261203042249_DeadlineOriginalKey", ct);
        var account = await AddAccountAsync(db, ct);
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO api_tokens (id, account_id, name, hash, include_private, created_at) VALUES ({Guid.CreateVersion7()}, {account}, 'HA', {new byte[32]}, false, now())", ct);

        await Migrator(db).MigrateAsync(ct);

        Assert.Equal(["Read"], await db.Database.SqlQuery<string>($"SELECT scope AS \"Value\" FROM api_tokens").ToListAsync(ct));
    }

    [Fact]
    public async Task AContract_WithMeterReadingAndTariff_RoundTrips_AndGoesAsAWhole()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = postgres.CreateContext("contracts_round_trip");
        await Migrator(db).MigrateAsync(ct);
        var owner = await AddAccountAsync(db, ct);
        var bill = Document.Receive("Rechnung", s_at, owner, isPrivate: false);
        var contract = UtilityContract.Create(owner, false, Commodity.Gas, "Stadtwerke", "4711", s_at);
        contract.SetTerm(new ContractTerm(new DateOnly(2025, 1, 1), 24, 12), new NoticePeriod(6, NoticeUnit.Weeks), s_at);
        contract.SetCosts(new Money(84.5m, "EUR"), 0.123456m, s_at);
        var meter = Meter.Create(contract.Id, Commodity.Gas, Unit.CubicMetre, "G-1", 10.123456m, s_at);
        var reading = Reading.Record(meter.Id, new DateOnly(2026, 12, 31), 12345.678m, ReadingSource.Invoice, bill.Id, s_at);
        var prices = new TariffPrices(new PriceComponent(0.123456m, PriceBasis.PerUnit), new PriceComponent(14.5m, PriceBasis.PerMonth), "EUR", false, 0.19m);
        var tariff = Tariff.Create(contract.Id, Commodity.Gas, new DateOnly(2026, 1, 1), null, Unit.KilowattHour, prices, "Bonus", bill.Id, s_at);
        var bare = UtilityContract.Suggest(owner, true, Commodity.Water, "Wasserwerk", null, s_at);
        db.AddRange(bill, contract, bare, meter, reading, tariff);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();

        var stored = await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == contract.Id, ct);
        var storedBare = await db.Contracts.AsNoTracking().SingleAsync(c => c.Id == bare.Id, ct);
        Assert.Equal((contract.Term, contract.Notice, contract.MonthlyPrepayment, contract.TargetPrice), (stored.Term, stored.Notice, stored.MonthlyPrepayment, stored.TargetPrice));
        Assert.Equal((Commodity.Gas, ContractState.Active, "4711"), (stored.Commodity, stored.State, stored.ContractNumber));
        Assert.Equal(((ContractTerm?)null, (NoticePeriod?)null, (Money?)null, ContractState.Suggested), (storedBare.Term, storedBare.Notice, storedBare.MonthlyPrepayment, storedBare.State));
        var storedMeter = await db.Meters.AsNoTracking().SingleAsync(ct);
        Assert.Equal(
            (Commodity.Gas, Unit.CubicMetre, "G-1", (decimal?)10.123456m),
            (storedMeter.Commodity, storedMeter.Unit, storedMeter.Number, storedMeter.KilowattHoursPerCubicMetre));
        var storedReading = await db.Readings.AsNoTracking().SingleAsync(ct);
        Assert.Equal((12345.678m, ReadingSource.Invoice, true, (Guid?)bill.Id), (storedReading.Value, storedReading.Source, storedReading.NeedsReview, storedReading.DocumentId));
        var storedTariff = await db.Tariffs.AsNoTracking().SingleAsync(ct);
        Assert.Equal((prices, "Bonus", true), (storedTariff.Prices, storedTariff.BonusNote, storedTariff.NeedsReview));

        await LinkAsync(db, bill.Id, contract.Id, ct);
        await AddAlertAsync(db, contract.Id, bill.Id, ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM contracts WHERE id = {contract.Id}", ct);

        Assert.Equal(0, await CountAsync(db, "meters", ct) + await CountAsync(db, "readings", ct) + await CountAsync(db, "tariffs", ct));
        Assert.Equal(0, await CountAsync(db, "contract_documents", ct) + await CountAsync(db, "contract_price_alerts", ct));
        Assert.Equal(1, await CountAsync(db, "contracts", ct));
    }

    [Fact]
    public async Task ADocument_BelongsToOneContract_AndDeletingIt_KeepsTheHistory()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = postgres.CreateContext("contracts_documents");
        await Migrator(db).MigrateAsync(ct);
        var owner = await AddAccountAsync(db, ct);
        var bill = Document.Receive("Rechnung", s_at, owner, isPrivate: false);
        var first = UtilityContract.Create(owner, false, Commodity.Electricity, "Stadtwerke", null, s_at);
        var second = UtilityContract.Create(owner, false, Commodity.Gas, "Gaswerk", null, s_at);
        var meter = Meter.Create(first.Id, Commodity.Electricity, Unit.KilowattHour, null, null, s_at);
        var prices = new TariffPrices(new PriceComponent(0.3m, PriceBasis.PerUnit), new PriceComponent(12m, PriceBasis.PerMonth), "EUR", true, null);
        var tariff = Tariff.Create(first.Id, Commodity.Electricity, new DateOnly(2026, 1, 1), null, Unit.KilowattHour, prices, null, bill.Id, s_at);
        db.AddRange(bill, first, second, meter, tariff, Reading.Record(meter.Id, new DateOnly(2026, 12, 31), 1m, ReadingSource.Invoice, bill.Id, s_at));
        await db.SaveChangesAsync(ct);
        await LinkAsync(db, bill.Id, first.Id, ct);
        await AddAlertAsync(db, first.Id, bill.Id, ct);

        var twice = await Assert.ThrowsAsync<PostgresException>(() => LinkAsync(db, bill.Id, second.Id, ct));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, twice.SqlState);

        await db.Database.ExecuteSqlAsync($"DELETE FROM documents WHERE id = {bill.Id}", ct);

        Assert.Equal(0, await CountAsync(db, "contract_documents", ct));
        Assert.Equal((1, 1, 1), (await CountAsync(db, "readings", ct), await CountAsync(db, "tariffs", ct), await CountAsync(db, "contract_price_alerts", ct)));
        Assert.Null((await db.Readings.AsNoTracking().SingleAsync(ct)).DocumentId);
        Assert.Null((await db.Tariffs.AsNoTracking().SingleAsync(ct)).DocumentId);
        Assert.Equal(
            0,
            await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM contract_price_alerts WHERE document_id IS NOT NULL").SingleAsync(ct));
    }

    [Fact]
    public async Task AMeter_KeepsOneValuePerDay_AContractOneMeter_AndOneTariffPerFirstDay()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = postgres.CreateContext("contracts_unique");
        await Migrator(db).MigrateAsync(ct);
        var owner = await AddAccountAsync(db, ct);
        var contract = UtilityContract.Create(owner, false, Commodity.Water, "Wasserwerk", null, s_at);
        var meter = Meter.Create(contract.Id, Commodity.Water, Unit.CubicMetre, null, null, s_at);
        var day = new DateOnly(2026, 12, 31);
        db.AddRange(contract, meter, Reading.Record(meter.Id, day, 1m, ReadingSource.HomeAssistant, null, s_at), WaterTariff(contract.Id, day));
        await db.SaveChangesAsync(ct);

        var sameDay = await SaveFailsAsync(db, Reading.Record(meter.Id, day, 2m, ReadingSource.Manual, null, s_at), ct);
        var secondMeter = await SaveFailsAsync(db, Meter.Create(contract.Id, Commodity.Water, Unit.CubicMetre, null, null, s_at), ct);
        var secondTariff = await SaveFailsAsync(db, WaterTariff(contract.Id, day), ct);

        Assert.All([sameDay, secondMeter, secondTariff], state => Assert.Equal(PostgresErrorCodes.UniqueViolation, state));
    }

    private static Tariff WaterTariff(Guid contract, DateOnly from) =>
        Tariff.Create(
            contract, Commodity.Water, from, null, Unit.CubicMetre,
            new TariffPrices(new PriceComponent(2m, PriceBasis.PerUnit), new PriceComponent(5m, PriceBasis.PerMonth), "EUR", true, null),
            null, null, s_at);

    private static async Task<string> SaveFailsAsync(AppDbContext db, object entity, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        db.Add(entity);
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(ct));
        return ((PostgresException)failure.InnerException!).SqlState;
    }

    [Fact]
    public async Task APostalAddress_GoesWithItsAccount()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = postgres.CreateContext("contracts_address");
        await Migrator(db).MigrateAsync(ct);
        var account = await AddAccountAsync(db, ct);
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO account_postal_addresses (account_id, secret, updated_at) VALUES ({account}, {new byte[] { 1 }}, now())", ct);

        await db.Database.ExecuteSqlAsync($"DELETE FROM users WHERE id = {account}", ct);

        Assert.Equal(0, await CountAsync(db, "account_postal_addresses", ct));
    }

    private static Task<int> LinkAsync(AppDbContext db, Guid document, Guid contract, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync(
            $"INSERT INTO contract_documents (document_id, contract_id, suggested, linked_at) VALUES ({document}, {contract}, false, now())", ct);

    private static Task<int> AddAlertAsync(AppDbContext db, Guid contract, Guid document, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO contract_price_alerts (id, contract_id, document_id, effective_from, old_working_price, new_working_price, currency, created_at)
            VALUES ({Guid.CreateVersion7()}, {contract}, {document}, '2027-02-01', 0.30, 0.35, 'EUR', now())
            """,
            ct);

    // The table name is a literal of this class, never input.
#pragma warning disable EF1003
    private static Task<int> CountAsync(AppDbContext db, string table, CancellationToken ct) =>
        db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM " + table).SingleAsync(ct);
#pragma warning restore EF1003

    private static async Task<Guid> AddAccountAsync(AppDbContext db, CancellationToken ct)
    {
        var account = Guid.CreateVersion7();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO users (id, display_name, is_admin, email_confirmed, phone_number_confirmed, two_factor_enabled, lockout_enabled, access_failed_count)
            VALUES ({account}, 'x', false, false, false, false, true, 0)
            """,
            ct);
        return account;
    }

    private static DatabaseMigrator Migrator(AppDbContext db) =>
        new(db, TimeProvider.System, NullLogger<DatabaseMigrator>.Instance);
}
