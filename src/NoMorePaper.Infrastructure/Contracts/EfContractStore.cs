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
    private readonly List<Guid> _discarding = [];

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
        // Meter, readings, tariffs, links and alerts go with it through the foreign keys' cascade. Two things do not: the
        // alerts' automatic special cancellations (their key only lets go), and the documents' wish not to be suggested
        // for a contract again: without the block the next run would bring the discarded suggestion back. Both are done in
        // SaveAsync, in one transaction with the delete, so a failed discard leaves no block behind.
        _discarding.Add(contract.Id);
        db.Contracts.Remove(contract);
        return Task.CompletedTask;
    }

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        if (_discarding.Count == 0)
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        var discarding = _discarding.ToList();
        _discarding.Clear();
        var own = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false) : null;
        try
        {
            foreach (var id in discarding)
            {
                // The contract row first: a document linked by hand meanwhile waits here (its insert takes a share lock on
                // the contract) and is then in the list the blocks are made from, or is refused by the foreign key.
                await db.Database.ExecuteSqlAsync($"SELECT 1 FROM contracts WHERE id = {id} FOR UPDATE", cancellationToken).ConfigureAwait(false);
                await db.Database.ExecuteSqlAsync(
                    $"INSERT INTO contract_link_blocks (document_id, blocked_at) SELECT document_id, now() FROM contract_documents WHERE contract_id = {id} ON CONFLICT (document_id) DO NOTHING",
                    cancellationToken).ConfigureAwait(false);
                await new ContractFindings(db).RemoveAlertCancellationsAsync(id, cancellationToken).ConfigureAwait(false);
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            if (own is not null)
            {
                await own.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            if (own is not null)
            {
                await own.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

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
