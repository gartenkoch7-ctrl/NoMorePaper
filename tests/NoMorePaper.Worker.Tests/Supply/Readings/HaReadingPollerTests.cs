using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Application.Documents;
using NoMorePaper.Application.Security;
using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Application.Supply.Readings.HomeAssistant;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Worker.Supply.Readings;
using NoMorePaper.Worker.Tests.Processing;
using Xunit;

namespace NoMorePaper.Worker.Tests.Supply.Readings;

/// <summary>When the daily Home Assistant fetch runs (ADR-0029): from the late hour on, once a day, and again after a failure.</summary>
public sealed class HaReadingPollerTests
{
    private readonly Clock _time = new(new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));
    private readonly CountingStore _store = new();
    private readonly RecordingLogger<HaReadingPoller> _log = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task BeforeTheLateHour_NothingIsFetched()
    {
        using var poller = Poller();

        Assert.False(await poller.RunOnceAsync(Ct));

        Assert.Equal(0, _store.Runs);
    }

    [Fact]
    public async Task FromTheLateHourOn_ItFetchesOnce_AndAgainTheNextDay()
    {
        using var poller = Poller();
        _time.Now = new DateTimeOffset(2026, 12, 14, 23, 5, 0, TimeSpan.Zero);

        Assert.True(await poller.RunOnceAsync(Ct));
        _time.Now = new DateTimeOffset(2026, 12, 14, 23, 20, 0, TimeSpan.Zero);
        Assert.False(await poller.RunOnceAsync(Ct));
        _time.Now = new DateTimeOffset(2026, 12, 15, 23, 5, 0, TimeSpan.Zero);
        Assert.True(await poller.RunOnceAsync(Ct));

        Assert.Equal(2, _store.Runs);
    }

    [Fact]
    public async Task AFailedRun_IsLogged_AndTriedAgainAtTheNextCheck()
    {
        using var poller = Poller();
        _time.Now = new DateTimeOffset(2026, 12, 14, 23, 5, 0, TimeSpan.Zero);
        _store.Fail = true;

        Assert.False(await poller.RunOnceAsync(Ct));
        _store.Fail = false;
        Assert.True(await poller.RunOnceAsync(Ct));

        Assert.Contains(2801, _log.EventIds);
        Assert.Equal(2, _store.Runs);
    }

    private HaReadingPoller Poller()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_time);
        services.AddSingleton<IHaSourceStore>(_store);
        services.AddSingleton<IHaClient>(new NoClient());
        services.AddSingleton<ISecretProtector>(new NoSecrets());
        services.AddSingleton<IReadingStore>(new NoReadings());
        services.AddSingleton<IDocumentTextReader>(new NoDocuments());
        services.AddReadingPoller();
        var provider = services.BuildServiceProvider();
        return new HaReadingPoller(provider.GetRequiredService<IServiceScopeFactory>(), _time, _log);
    }

    // UTC as the household's zone, so the hour does not depend on the machine running the test.
    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    // Counts the runs by the first question PollHaReadings asks; no account means nothing to fetch.
    private sealed class CountingStore : IHaSourceStore
    {
        public int Runs { get; private set; }

        public bool Fail { get; set; }

        public Task<IReadOnlyList<Guid>> ListAccountsAsync(CancellationToken cancellationToken)
        {
            Runs++;
            return Fail ? throw new InvalidOperationException("database not reachable") : Task.FromResult<IReadOnlyList<Guid>>([]);
        }

        public Task<HaSource?> GetAsync(Guid accountId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> SaveAsync(Guid accountId, string baseAddress, byte[]? protectedToken, DateTimeOffset at, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<bool> DeleteAsync(Guid accountId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<HaMapping>> ListMappingsAsync(Guid accountId, ReaderScope who, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<bool> SetMappingAsync(Guid accountId, Guid contractId, string? sensor, ReaderScope who, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task RecordStatusAsync(Guid contractId, HaSensorStatus status, DateTimeOffset at, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class NoClient : IHaClient
    {
        public Task<HaProbe> ListSensorsAsync(Uri baseAddress, string accessToken, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<HaSensorValue> ReadAsync(Uri baseAddress, string accessToken, string sensor, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class NoSecrets : ISecretProtector
    {
        public byte[] Protect(string purpose, string secret) => throw new NotSupportedException();

        public string Unprotect(string purpose, byte[] data) => throw new NotSupportedException();
    }

    private sealed class NoReadings : IReadingStore
    {
        public Task<ContractMeter?> FindByContractAsync(Guid contractId, ReaderScope who, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<ContractMeter?> FindByMeterAsync(Guid meterId, ReaderScope who, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<Reading>> ListAsync(Guid meterId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public void Add(Reading reading) => throw new NotSupportedException();

        public Task<bool> SaveAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class NoDocuments : IDocumentTextReader
    {
        public Task<DocumentText?> GetAsync(Guid id, Guid viewerId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
