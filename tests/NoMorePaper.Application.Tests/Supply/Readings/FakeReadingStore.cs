using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Tests.Supply.Readings;

/// <summary>One contract with one meter and its values in memory, visible to its owner (and to others unless private).</summary>
internal sealed class FakeReadingStore : IReadingStore
{
    public FakeReadingStore(Unit unit = Unit.KilowattHour)
    {
        Owner = Guid.CreateVersion7();
        var at = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        Contract = UtilityContract.Create(Owner, false, Commodity.Electricity, "Stadtwerke Beispiel", null, at);
        Meter = Meter.Create(Contract.Id, unit == Unit.CubicMetre ? Commodity.Water : Commodity.Electricity, unit, "Z-1", null, at);
    }

    public Guid Owner { get; }

    public UtilityContract Contract { get; }

    public Meter Meter { get; }

    public List<Reading> Readings { get; } = [];

    /// <summary>The next <see cref="SaveAsync"/> loses against a parallel writer of the same day.</summary>
    public bool LoseNextSave { get; set; }

    public int Saves { get; private set; }

    public Task<ContractMeter?> FindByContractAsync(Guid contractId, ReaderScope who, CancellationToken cancellationToken) =>
        Task.FromResult(contractId == Contract.Id && Visible(who) ? Result() : null);

    public Task<ContractMeter?> FindByMeterAsync(Guid meterId, ReaderScope who, CancellationToken cancellationToken) =>
        Task.FromResult(meterId == Meter.Id && Visible(who) ? Result() : null);

    public Task<IReadOnlyList<Reading>> ListAsync(Guid meterId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Reading>>([.. Readings.Where(reading => reading.MeterId == meterId).OrderBy(reading => reading.Day)]);

    public void Add(Reading reading) => _pending.Add(reading);

    public Task<bool> SaveAsync(CancellationToken cancellationToken)
    {
        if (LoseNextSave)
        {
            LoseNextSave = false;
            _pending.Clear();
            return Task.FromResult(false);
        }

        Saves++;
        Readings.AddRange(_pending);
        _pending.Clear();
        return Task.FromResult(true);
    }

    private readonly List<Reading> _pending = [];

    private bool Visible(ReaderScope who) => !Contract.IsPrivate || (who.IncludePrivate && who.AccountId == Contract.OwnerId);

    private ContractMeter Result() => new(Meter, Contract.Id, Contract.Provider, Contract.Commodity);
}
