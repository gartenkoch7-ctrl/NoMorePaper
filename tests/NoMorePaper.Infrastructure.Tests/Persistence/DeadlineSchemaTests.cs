using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Infrastructure.Persistence;
using Npgsql;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Persistence;

/// <summary>The tables of M5 step 0 (migration <c>Deadlines</c>): mapping, foreign keys and what goes with what.</summary>
[Collection(SharedPostgres.Name)]
public sealed class DeadlineSchemaTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset s_at = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Migrate_FromM4b_LeavesExistingDocumentsUnscanned()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = postgres.CreateContext("deadlines_from_m4b");
        await db.GetService<IMigrator>().MigrateAsync("20261124120000_SplitParts", ct);
        var account = await AddAccountAsync(db, ct);
        var id = Guid.CreateVersion7();
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO documents (id, title, received_at, state, owner_id, is_private) VALUES ({id}, 'alt', now(), 'Done', {account}, false)", ct);

        await Migrator(db).MigrateAsync(ct);

        var document = await db.Documents.AsNoTracking().SingleAsync(d => d.Id == id, ct);
        Assert.Null(document.DeadlineScanAt);
        Assert.Empty(await db.Deadlines.ToListAsync(ct));
    }

    [Fact]
    public async Task ADeadline_RoundTrips_AndGoesWithItsDocument()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = postgres.CreateContext("deadlines_round_trip");
        await Migrator(db).MigrateAsync(ct);
        var document = Document.Receive("Rechnung", s_at, await AddAccountAsync(db, ct), isPrivate: false);
        document.MarkDeadlinesScanned(s_at);
        var payment = Deadline.Recognize(document.Id, DeadlineKind.Payment, new DateOnly(2026, 12, 15), null, "Rechnung bezahlen", new Money(84.2050m, "EUR"), s_at);
        var appointment = Deadline.CreateManual(document.Id, DeadlineKind.Appointment, new DateOnly(2027, 1, 7), new TimeOnly(9, 30), null, s_at);
        appointment.MarkDone(Guid.CreateVersion7(), s_at);
        db.AddRange(document, payment, appointment);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();

        var stored = await db.Deadlines.AsNoTracking().OrderBy(d => d.DueDate).ToListAsync(ct);
        Assert.Equal(((DateTimeOffset?)s_at, payment.Id), ((await db.Documents.SingleAsync(ct)).DeadlineScanAt, stored[0].Id));
        Assert.Equal((DeadlineKind.Payment, new Money(84.2050m, "EUR"), "Rechnung bezahlen", true), (stored[0].Kind, stored[0].Amount, stored[0].What, stored[0].IsAutomatic));
        Assert.Equal(((TimeOnly?)new TimeOnly(9, 30), DeadlineState.Done, DeadlineSource.Manual, (Money?)null), (stored[1].DueTime, stored[1].State, stored[1].Source, stored[1].Amount));

        await db.Database.ExecuteSqlAsync($"DELETE FROM documents WHERE id = {document.Id}", ct);
        Assert.Empty(await db.Deadlines.ToListAsync(ct));
    }

    [Fact]
    public async Task CalendarEvents_OutliveTheirDeadline_AndGoWithTheConnection_WhichGoesWithTheAccount()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = postgres.CreateContext("deadlines_calendar");
        await Migrator(db).MigrateAsync(ct);
        var account = await AddAccountAsync(db, ct);
        var deadline = Guid.CreateVersion7();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO calendar_connections (account_id, calendar_url, status, secret, updated_at)
            VALUES ({account}, 'https://caldav.example/cal/', 'Ok', '\x01'::bytea, now())
            """,
            ct);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO calendar_events (account_id, deadline_id, href, content_hash, synced_at)
            VALUES ({account}, {deadline}, 'https://caldav.example/cal/x.ics', {new string('a', 64)}, now())
            """,
            ct);
        await db.Database.ExecuteSqlAsync($"INSERT INTO deadline_kind_settings (account_id, kind, adoption, lead_days) VALUES ({account}, 'Payment', 'Never', 0)", ct);
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO api_tokens (id, account_id, name, hash, include_private, created_at) VALUES ({Guid.CreateVersion7()}, {account}, 'HA', {new byte[32]}, false, now())", ct);

        // The deadline was never stored: the event does not depend on it.
        Assert.Equal(4, await CountAccountRowsAsync(db, ct));

        await db.Database.ExecuteSqlAsync($"DELETE FROM users WHERE id = {account}", ct);
        Assert.Equal(0, await CountAccountRowsAsync(db, ct));
    }

    [Fact]
    public async Task ApiTokens_KeepOnlyAFullHash_AndEachHashOnce()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = postgres.CreateContext("deadlines_tokens");
        await Migrator(db).MigrateAsync(ct);
        var account = await AddAccountAsync(db, ct);
        var hash = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();

        await InsertTokenAsync(db, account, hash, ct);

        var duplicate = await Assert.ThrowsAsync<PostgresException>(() => InsertTokenAsync(db, account, hash, ct));
        var tooShort = await Assert.ThrowsAsync<PostgresException>(() => InsertTokenAsync(db, account, new byte[16], ct));
        Assert.Equal((PostgresErrorCodes.UniqueViolation, PostgresErrorCodes.CheckViolation), (duplicate.SqlState, tooShort.SqlState));
    }

    private static Task<int> InsertTokenAsync(AppDbContext db, Guid account, byte[] hash, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync(
            $"INSERT INTO api_tokens (id, account_id, name, hash, include_private, created_at) VALUES ({Guid.CreateVersion7()}, {account}, 'HA', {hash}, false, now())", ct);

    private static Task<int> CountAccountRowsAsync(AppDbContext db, CancellationToken ct) =>
        db.Database.SqlQuery<int>(
            $"""
            SELECT ((SELECT count(*) FROM calendar_connections) + (SELECT count(*) FROM calendar_events)
                  + (SELECT count(*) FROM deadline_kind_settings) + (SELECT count(*) FROM api_tokens))::int AS "Value"
            """).SingleAsync(ct);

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
