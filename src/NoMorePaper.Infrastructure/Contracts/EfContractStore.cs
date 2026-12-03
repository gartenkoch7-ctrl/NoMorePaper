using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Persistence;

namespace NoMorePaper.Infrastructure.Contracts;

/// <summary>
/// Utility contracts in Postgres. Every read filters by the viewer in SQL: a contract counts only if it is the
/// viewer's or not private (ADR-0023, as for documents), and so does a document on it; documents in the trash are
/// out through the named query filter on documents (<see cref="TrashSql"/>).
/// </summary>
public sealed partial class EfContractStore(AppDbContext db) : IContractStore
{
    public async Task<IReadOnlyList<ContractBundle>> ListVisibleAsync(Guid viewerId, CancellationToken cancellationToken) =>
        await BundlesAsync(VisibleTo(viewerId).AsNoTracking(), cancellationToken).ConfigureAwait(false);

    public async Task<ContractBundle?> GetAsync(Guid contractId, Guid viewerId, CancellationToken cancellationToken) =>
        (await BundlesAsync(VisibleTo(viewerId).AsNoTracking().Where(contract => contract.Id == contractId), cancellationToken).ConfigureAwait(false))
            .SingleOrDefault();

    public Task<UtilityContract?> FindAsync(Guid contractId, Guid viewerId, CancellationToken cancellationToken) =>
        VisibleTo(viewerId).SingleOrDefaultAsync(contract => contract.Id == contractId, cancellationToken);

    public Task<bool> HasMeterAsync(Guid contractId, CancellationToken cancellationToken) =>
        db.Meters.AnyAsync(meter => meter.ContractId == contractId, cancellationToken);

    public Task AddAsync(UtilityContract contract, Meter meter, CancellationToken cancellationToken)
    {
        db.Contracts.Add(contract);
        db.Meters.Add(meter);
        return Task.CompletedTask;
    }

    public Task AddMeterAsync(Meter meter, CancellationToken cancellationToken)
    {
        db.Meters.Add(meter);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(UtilityContract contract, CancellationToken cancellationToken)
    {
        // Meter, readings, tariffs, links and alerts go with it through the foreign keys' cascade.
        db.Contracts.Remove(contract);
        return Task.CompletedTask;
    }

    public async Task SaveAsync(CancellationToken cancellationToken) =>
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

    // The contracts of the viewer and the shared ones, by provider; the ids tell the rest which rows to load.
    private IQueryable<UtilityContract> VisibleTo(Guid viewerId) =>
        db.Contracts.Where(contract => contract.OwnerId == viewerId || !contract.IsPrivate);

    // Four queries however many contracts there are: contracts, meters, tariffs, readings.
    private async Task<IReadOnlyList<ContractBundle>> BundlesAsync(IQueryable<UtilityContract> query, CancellationToken cancellationToken)
    {
        var contracts = await query.OrderBy(contract => contract.Provider).ThenBy(contract => contract.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        if (contracts.Count == 0)
        {
            return [];
        }

        var ids = contracts.Select(contract => contract.Id).ToList();
        var meters = await db.Meters.AsNoTracking().Where(meter => ids.Contains(meter.ContractId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        var tariffs = await db.Tariffs.AsNoTracking().Where(tariff => ids.Contains(tariff.ContractId))
            .OrderBy(tariff => tariff.ValidFrom).ToListAsync(cancellationToken).ConfigureAwait(false);
        var meterIds = meters.Select(meter => meter.Id).ToList();
        var readings = await db.Readings.AsNoTracking().Where(reading => meterIds.Contains(reading.MeterId))
            .OrderBy(reading => reading.Day).ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. contracts.Select(contract =>
        {
            var meter = meters.SingleOrDefault(found => found.ContractId == contract.Id);
            return new ContractBundle(
                contract,
                meter,
                [.. tariffs.Where(tariff => tariff.ContractId == contract.Id)],
                meter is null ? [] : [.. readings.Where(reading => reading.MeterId == meter.Id)]);
        })];
    }
}
