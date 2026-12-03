using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Classification;

namespace NoMorePaper.Application.Supply.Alerts;

/// <summary>Reads and saves the alert settings of the signed-in account.</summary>
public sealed class AccountAlertSettings(IAlertSettingsStore store, ICurrentAccount current, TimeProvider time, ILogger<AccountAlertSettings> logger)
{
    public Task<AlertSettings> GetAsync(CancellationToken cancellationToken) => store.GetAsync(current.Id, cancellationToken);

    public async Task<ChangeOutcome> SaveAsync(AlertSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!await current.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            return ChangeOutcome.AccountGone;
        }

        if (!settings.IsValid)
        {
            logger.AlertSettingsRefused(current.Id);
            return ChangeOutcome.Invalid;
        }

        await store.SaveAsync(current.Id, settings, time.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        logger.AlertSettingsSaved(current.Id, settings.PriceIncrease, settings.HighUsage, settings.Prepayment);
        return ChangeOutcome.Changed;
    }
}
