using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Supply.Alerts;
using NoMorePaper.Infrastructure.Persistence;

namespace NoMorePaper.Infrastructure.Supply.Alerts;

internal sealed class EfAlertSettingsStore(AppDbContext db) : IAlertSettingsStore
{
    public async Task<AlertSettings> GetAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var row = await db.Set<AlertSettingsRow>().AsNoTracking()
            .SingleOrDefaultAsync(found => found.AccountId == accountId, cancellationToken).ConfigureAwait(false);
        return row is null
            ? AlertSettings.Default
            : new AlertSettings(row.PriceIncrease, row.HighUsage, row.Prepayment, row.HighUsageFactor, row.PrepaymentThreshold);
    }

    public async Task SaveAsync(Guid accountId, AlertSettings settings, DateTimeOffset at, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var rows = db.Set<AlertSettingsRow>();
        var row = await rows.SingleOrDefaultAsync(found => found.AccountId == accountId, cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            row = new AlertSettingsRow { AccountId = accountId };
            rows.Add(row);
        }

        row.PriceIncrease = settings.PriceIncrease;
        row.HighUsage = settings.HighUsage;
        row.Prepayment = settings.Prepayment;
        row.HighUsageFactor = settings.HighUsageFactor;
        row.PrepaymentThreshold = settings.PrepaymentThreshold;
        row.UpdatedAt = at.ToUniversalTime();
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
