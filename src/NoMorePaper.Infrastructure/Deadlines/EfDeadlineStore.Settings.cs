using Microsoft.EntityFrameworkCore;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Infrastructure.Deadlines;

// An account's handling of each deadline kind. Only what differs from the factory setting is stored.
public sealed partial class EfDeadlineStore
{
    public async Task<IReadOnlyList<DeadlineKindSetting>> GetSettingsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<DeadlineKindSettingRow>().AsNoTracking()
            .Where(row => row.AccountId == accountId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return [.. rows.Select(row => new DeadlineKindSetting(row.Kind, row.Adoption, row.LeadDays))];
    }

    public async Task<bool> SetSettingsAsync(Guid accountId, IReadOnlyList<DeadlineKindSetting> settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // The account's row first: two saves at once run one after the other instead of inserting the same key
            // twice, and an account deleted meanwhile keeps no settings (nothing is written).
            var account = await db.Database
                .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM users WHERE id = {accountId} FOR NO KEY UPDATE")
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            if (account.Count == 0)
            {
                return false;
            }

            await ReplaceSettingsAsync(accountId, settings, cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
    }

    private async Task ReplaceSettingsAsync(Guid accountId, IReadOnlyList<DeadlineKindSetting> settings, CancellationToken cancellationToken)
    {
        var wanted = settings.Where(setting => setting != DeadlineDefaults.For(setting.Kind)).ToDictionary(setting => setting.Kind);
        var rows = db.Set<DeadlineKindSettingRow>();
        var stored = await rows.Where(row => row.AccountId == accountId).ToListAsync(cancellationToken).ConfigureAwait(false);

        // Rows are updated in place: a removed and an added row with the same key cannot share one change.
        foreach (var row in stored)
        {
            if (wanted.Remove(row.Kind, out var setting))
            {
                row.Adoption = setting.Adoption;
                row.LeadDays = setting.LeadDays;
            }
            else
            {
                rows.Remove(row);
            }
        }

        rows.AddRange(wanted.Values.Select(setting => new DeadlineKindSettingRow
        {
            AccountId = accountId,
            Kind = setting.Kind,
            Adoption = setting.Adoption,
            LeadDays = setting.LeadDays,
        }));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
