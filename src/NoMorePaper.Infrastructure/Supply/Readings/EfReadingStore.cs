using Microsoft.EntityFrameworkCore;
using Npgsql;
using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Persistence;

namespace NoMorePaper.Infrastructure.Supply.Readings;

/// <summary>Meters and meter values in Postgres (<c>meters</c>, <c>readings</c>); one value per meter and day is the unique index.</summary>
public sealed class EfReadingStore(AppDbContext db) : IReadingStore
{
    private const string UniqueViolation = "23505";

    public async Task<ContractMeter?> FindByContractAsync(Guid contractId, ReaderScope who, CancellationToken cancellationToken) =>
        ToResult(await VisibleMeters.For(db, who).Where(row => row.ContractId == contractId).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false));

    public async Task<ContractMeter?> FindByMeterAsync(Guid meterId, ReaderScope who, CancellationToken cancellationToken) =>
        ToResult(await VisibleMeters.For(db, who).Where(row => row.Meter.Id == meterId).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false));

    public async Task<IReadOnlyList<Reading>> ListAsync(Guid meterId, CancellationToken cancellationToken) =>
        await db.Readings.Where(reading => reading.MeterId == meterId).OrderBy(reading => reading.Day).ToListAsync(cancellationToken).ConfigureAwait(false);

    public void Add(Reading reading) => db.Readings.Add(reading);

    public async Task<bool> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException exception)
        {
            // The pending entities are stale now, whatever failed; the caller loads the day again or gives up.
            db.ChangeTracker.Clear();
            if (exception.InnerException is PostgresException { SqlState: UniqueViolation })
            {
                return false;
            }

            throw;
        }
    }

    private static ContractMeter? ToResult(VisibleMeterRow? row) =>
        row is null ? null : new ContractMeter(row.Meter, row.ContractId, row.Provider, row.Commodity);
}
