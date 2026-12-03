using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Infrastructure.Persistence;

namespace NoMorePaper.Infrastructure.Supply.Readings;

/// <summary>
/// The meters of the contracts a reader may see: those that are not suggestions and are shared or the reader's own
/// (private ones only while the scope includes them, ADR-0023).
/// </summary>
internal static class VisibleMeters
{
    public static IQueryable<VisibleMeterRow> For(AppDbContext db, ReaderScope who)
    {
        var account = who.AccountId;
        var includePrivate = who.IncludePrivate;
        return from meter in db.Meters.AsNoTracking()
               join contract in db.Contracts.AsNoTracking() on meter.ContractId equals contract.Id
               where contract.State != ContractState.Suggested
                     && (!contract.IsPrivate || (includePrivate && contract.OwnerId == account))
               select new VisibleMeterRow { Meter = meter, ContractId = contract.Id, Provider = contract.Provider, Commodity = contract.Commodity };
    }
}
