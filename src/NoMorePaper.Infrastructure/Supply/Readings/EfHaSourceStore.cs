using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Application.Supply.Readings.HomeAssistant;
using NoMorePaper.Infrastructure.Persistence;
using Npgsql;

namespace NoMorePaper.Infrastructure.Supply.Readings;

/// <summary>Home Assistant as a meter source in Postgres (<c>ha_sources</c>, <c>ha_sensor_mappings</c>).</summary>
public sealed class EfHaSourceStore(AppDbContext db) : IHaSourceStore
{
    public async Task<HaSource?> GetAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var row = await db.Set<HaSourceRow>().AsNoTracking().SingleOrDefaultAsync(found => found.AccountId == accountId, cancellationToken).ConfigureAwait(false);
        return row is null ? null : new HaSource(row.AccountId, row.BaseAddress, row.Token);
    }

    public async Task<bool> SaveAsync(Guid accountId, string baseAddress, byte[]? protectedToken, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var row = await db.Set<HaSourceRow>().SingleOrDefaultAsync(found => found.AccountId == accountId, cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            if (protectedToken is null)
            {
                return false;
            }

            row = new HaSourceRow { AccountId = accountId, Token = protectedToken };
            db.Set<HaSourceRow>().Add(row);
        }
        else if (protectedToken is not null)
        {
            row.Token = protectedToken;
        }

        row.BaseAddress = baseAddress;
        row.UpdatedAt = at.ToUniversalTime();
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation })
        {
            // The account was removed between the check and the insert (foreign key); nothing is kept.
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task<bool> DeleteAsync(Guid accountId, CancellationToken cancellationToken) =>
        await db.Set<HaSourceRow>().Where(row => row.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;

    public async Task<IReadOnlyList<HaMapping>> ListMappingsAsync(Guid accountId, ReaderScope who, CancellationToken cancellationToken)
    {
        var meters = await VisibleMeters.For(db, who).ToListAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.Set<HaMappingRow>().AsNoTracking().Where(row => row.AccountId == accountId).ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. meters
            .OrderBy(meter => meter.Provider, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(meter => meter.ContractId)
            .Select(meter =>
            {
                var row = rows.Find(found => found.ContractId == meter.ContractId);
                return new HaMapping(
                    meter.ContractId, meter.Meter.Id, meter.Provider, meter.Commodity, meter.Meter.Unit,
                    row?.Sensor, row is null ? HaSensorStatus.NotChecked : StatusOf(row.Status), row?.CheckedAt);
            })];
    }

    public async Task<bool> SetMappingAsync(Guid accountId, Guid contractId, string? sensor, ReaderScope who, CancellationToken cancellationToken)
    {
        if (!await VisibleMeters.For(db, who).AnyAsync(meter => meter.ContractId == contractId, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        if (sensor is null)
        {
            await db.Set<HaMappingRow>().Where(row => row.ContractId == contractId && row.AccountId == accountId)
                .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }

        var existing = await db.Set<HaMappingRow>().SingleOrDefaultAsync(row => row.ContractId == contractId, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.AccountId != accountId)
        {
            // Another member assigned this meter first; taking it over would silently stop their fetch.
            return false;
        }

        if (existing is null)
        {
            db.Set<HaMappingRow>().Add(new HaMappingRow { ContractId = contractId, AccountId = accountId, Sensor = sensor, Status = nameof(HaSensorStatus.NotChecked) });
        }
        else
        {
            existing.Sensor = sensor;
            existing.Status = nameof(HaSensorStatus.NotChecked);
            existing.CheckedAt = null;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation })
        {
            // Two members assigned the meter at once (the contract is the key), or the account or contract is gone: the
            // one that lost is told as for a meter another member has, never as a server error.
            db.ChangeTracker.Clear();
            return false;
        }

        db.ChangeTracker.Clear();
        return true;
    }

    public async Task RecordStatusAsync(Guid contractId, HaSensorStatus status, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var name = status.ToString();
        var utc = at.ToUniversalTime();
        await db.Set<HaMappingRow>().Where(row => row.ContractId == contractId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(row => row.Status, name).SetProperty(row => row.CheckedAt, utc), cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Guid>> ListAccountsAsync(CancellationToken cancellationToken) =>
        await db.Set<HaSourceRow>().AsNoTracking().Select(row => row.AccountId).ToListAsync(cancellationToken).ConfigureAwait(false);

    // An unknown name (written by a newer version) shows as "not checked", never as a success.
    private static HaSensorStatus StatusOf(string name) =>
        Enum.TryParse<HaSensorStatus>(name, out var status) && Enum.IsDefined(status) ? status : HaSensorStatus.NotChecked;
}
