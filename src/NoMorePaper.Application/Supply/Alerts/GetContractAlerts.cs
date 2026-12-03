using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Application.Deadlines;

namespace NoMorePaper.Application.Supply.Alerts;

/// <summary>The notes of one contract the signed-in account sees, by the account's settings (M6 track G).</summary>
public sealed class GetContractAlerts(
    IContractStore contracts, IAlertSettingsStore settings, ICurrentAccount current, TimeProvider time, ILogger<GetContractAlerts> logger)
{
    /// <returns>The notes, none for an inactive contract, or <c>null</c> if the contract does not exist or the account may not see it.</returns>
    public async Task<IReadOnlyList<ContractAlert>?> GetAsync(Guid contractId, CancellationToken cancellationToken)
    {
        var bundle = await contracts.GetAsync(contractId, current.Id, cancellationToken).ConfigureAwait(false);
        if (bundle is null)
        {
            return null;
        }

        var alert = await contracts.OpenPriceAlertAsync(contractId, cancellationToken).ConfigureAwait(false);
        var chosen = await settings.GetAsync(current.Id, cancellationToken).ConfigureAwait(false);
        var notes = ContractAlertRules.Evaluate(bundle, alert, chosen, DeadlineClock.Today(time.GetUtcNow()));
        logger.AlertsEvaluated(contractId, notes.Count);
        return notes;
    }
}
