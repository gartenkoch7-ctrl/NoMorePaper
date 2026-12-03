using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Application.Supply.Readings.HomeAssistant;

namespace NoMorePaper.Application.Tests.Supply.Readings;

/// <summary>Home Assistant sources and sensor assignments in memory for one contract of a <see cref="FakeReadingStore"/>.</summary>
internal sealed class FakeHaSourceStore(FakeReadingStore readings) : IHaSourceStore
{
    public Dictionary<Guid, (string Address, byte[] Token)> Sources { get; } = [];

    public string? Sensor { get; set; }

    public Guid? SensorAccount { get; set; }

    public HaSensorStatus Status { get; private set; } = HaSensorStatus.NotChecked;

    public Task<HaSource?> GetAsync(Guid accountId, CancellationToken cancellationToken) =>
        Task.FromResult(Sources.TryGetValue(accountId, out var source) ? new HaSource(accountId, source.Address, source.Token) : null);

    public Task<bool> SaveAsync(Guid accountId, string baseAddress, byte[]? protectedToken, DateTimeOffset at, CancellationToken cancellationToken)
    {
        if (protectedToken is null && !Sources.ContainsKey(accountId))
        {
            return Task.FromResult(false);
        }

        Sources[accountId] = (baseAddress, protectedToken ?? Sources[accountId].Token);
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(Guid accountId, CancellationToken cancellationToken)
    {
        Sensor = null;
        return Task.FromResult(Sources.Remove(accountId));
    }

    public Task<IReadOnlyList<HaMapping>> ListMappingsAsync(Guid accountId, ReaderScope who, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<HaMapping>>(
        [
            new HaMapping(readings.Contract.Id, readings.Meter.Id, readings.Contract.Provider, readings.Contract.Commodity, readings.Meter.Unit,
                SensorAccount is null || SensorAccount == accountId ? Sensor : null, Status, null),
        ]);

    public Task<bool> SetMappingAsync(Guid accountId, Guid contractId, string? sensor, ReaderScope who, CancellationToken cancellationToken)
    {
        if (contractId != readings.Contract.Id)
        {
            return Task.FromResult(false);
        }

        Sensor = sensor;
        SensorAccount = accountId;
        return Task.FromResult(true);
    }

    public Task RecordStatusAsync(Guid contractId, HaSensorStatus status, DateTimeOffset at, CancellationToken cancellationToken)
    {
        Status = status;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Guid>> ListAccountsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Guid>>([.. Sources.Keys]);
}
