using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NoMorePaper.Application.Calendar;
using NoMorePaper.Application.Links;
using NoMorePaper.Application.Security;
using NoMorePaper.Infrastructure.Calendar;
using NoMorePaper.Infrastructure.Persistence;
using NoMorePaper.Worker.Calendar;
using NoMorePaper.Worker.Tests.Persistence;
using NoMorePaper.Worker.Tests.Processing;
using Xunit;

namespace NoMorePaper.Worker.Tests.Calendar;

/// <summary>
/// The Worker's calendar sync (ADR-0028) against Postgres: a run covers every connected account and counts the
/// failed ones; a failed run is logged and never stops the Worker host.
/// </summary>
[Collection(SharedPostgres.Name)]
public sealed class CalendarSyncServiceTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 14, 8, 0, 0, TimeSpan.Zero);

    private readonly ManualTimeProvider _time = new(s_now);
    private readonly RecordingLogger<CalendarSyncService> _log = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ARun_CoversEveryConnectedAccount_AndCountsTheFailedOnes()
    {
        const string database = "calendar_sync_service";
        await using (var db = postgres.CreateContext(database))
        {
            await new DatabaseMigrator(db, TimeProvider.System, NullLogger<DatabaseMigrator>.Instance).MigrateAsync(Ct);
        }

        await using var services = Services(database, withSync: true);
        using var service = new CalendarSyncService(services.GetRequiredService<IServiceScopeFactory>(), _time, _log);
        Assert.Equal((0, 0), await service.RunOnceAsync(Ct));

        // Credentials that no longer open count as refused: the account fails without a request to the calendar.
        var anna = Guid.CreateVersion7();
        await using (var db = postgres.CreateContext(database))
        {
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO users (id, display_name, is_admin, email_confirmed, phone_number_confirmed, two_factor_enabled, lockout_enabled, access_failed_count)
                VALUES ({anna}, 'Anna', true, false, false, false, true, 0)
                """,
                Ct);
            await new EfCalendarStore(db).ConnectAsync(anna, new Uri("https://p01-caldav.icloud.com/1/calendars/n/"), [1, 2, 3], s_now, Ct);
        }

        Assert.Equal((0, 1), await service.RunOnceAsync(Ct));
        await using (var db = postgres.CreateContext(database))
        {
            var connection = await new EfCalendarStore(db).GetAsync(anna, Ct);
            Assert.Equal((CalendarSyncStatus.AuthFailed, CalendarProblems.Secret), (connection!.Status, connection.Problem));
        }

        Assert.Empty(_log.EventIds); // a run that went through is logged by SyncAllCalendars (5909)
    }

    [Fact]
    public async Task AFailedRun_IsLogged_AndDoesNotStopTheHost()
    {
        await using var services = Services("calendar_sync_service_broken", withSync: false);
        using var service = new CalendarSyncService(services.GetRequiredService<IServiceScopeFactory>(), _time, _log);

        Assert.Null(await service.RunOnceAsync(Ct));

        await service.StartAsync(Ct);

        // Since .NET 10 ExecuteAsync runs on the thread pool, so stopping right away could cancel the first run.
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (_log.Entries.Count < 3 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10, Ct);
        }

        await service.StopAsync(Ct);
        Assert.False(service.ExecuteTask!.IsFaulted);
        Assert.Equal([2702, 2700, 2702], _log.EventIds);
    }

    private ServiceProvider Services(string database, bool withSync)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_time);
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(postgres.ConnectionString(database)));
        services.AddScoped<ICalendarStore, EfCalendarStore>();
        services.AddSingleton<ICalendarClient, UnusedCalendar>();
        services.AddSingleton<ISecretProtector, LostKeys>();
        services.AddSingleton<IAppLinks, NoLinks>();
        if (withSync)
        {
            services.AddCalendarSync();
        }

        return services.BuildServiceProvider();
    }

    private sealed class UnusedCalendar : ICalendarClient
    {
        public string EventFormat => "UTC";

        public Uri EventAddress(Uri calendar, Guid deadlineId) => throw new NotSupportedException();

        public Task<Uri> DiscoverAsync(CalendarCredentials credentials, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<RemoteCalendarEvent> PutAsync(
            CalendarCredentials credentials, Uri calendar, CalendarEvent calendarEvent, CalendarPrecondition precondition, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task DeleteAsync(CalendarCredentials credentials, Uri eventAddress, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<RemoteCalendarEvent>> ListEtagsAsync(CalendarCredentials credentials, Uri calendar, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    // As if the Data Protection keys were lost: no stored secret opens.
    private sealed class LostKeys : ISecretProtector
    {
        public byte[] Protect(string purpose, string secret) => throw new NotSupportedException();

        public string Unprotect(string purpose, byte[] data) => throw new SecretUnreadableException();
    }

    private sealed class NoLinks : IAppLinks
    {
        public Uri? Document(Guid id) => null;
    }
}
