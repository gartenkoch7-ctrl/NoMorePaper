using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Classification;

namespace NoMorePaper.Application.Contracts;

/// <summary>
/// The owner of a contract checks what the recognition read from a bill or letter, or hides a hint (ADR-0029): confirms
/// a tariff or a meter value ("to be checked" goes away, and the next run of its document no longer replaces it) or
/// dismisses the price increase hint (its special cancellation deadline stays). Somebody who may not see the contract
/// gets "not found", one who sees it but is not the owner "forbidden"; a value that is not one of the contract's is
/// "not found" as well.
/// </summary>
public sealed class ReviewContractValues(
    IContractStore contracts, IContractGuard guard, ICurrentAccount current, TimeProvider time, ILogger<ReviewContractValues> logger)
{
    public async Task<ChangeOutcome> ConfirmTariffAsync(Guid contractId, Guid tariffId, CancellationToken cancellationToken)
    {
        const string action = "confirm-tariff";
        var (contract, outcome) = await guard.LoadAsync(contractId, action, cancellationToken).ConfigureAwait(false);
        if (contract is null)
        {
            return outcome;
        }

        var tariff = await contracts.FindTariffAsync(contractId, tariffId, cancellationToken).ConfigureAwait(false);
        if (tariff is null)
        {
            return Refused(action, contractId);
        }

        tariff.Confirm(time.GetUtcNow());
        if (!await contracts.TrySaveAsync(cancellationToken).ConfigureAwait(false))
        {
            return Refused(action, contractId);
        }

        logger.TariffConfirmed(tariffId, contractId, current.Id);
        return ChangeOutcome.Changed;
    }

    public async Task<ChangeOutcome> ConfirmReadingAsync(Guid contractId, Guid readingId, CancellationToken cancellationToken)
    {
        const string action = "confirm-reading";
        var (contract, outcome) = await guard.LoadAsync(contractId, action, cancellationToken).ConfigureAwait(false);
        if (contract is null)
        {
            return outcome;
        }

        var reading = await contracts.FindReadingAsync(contractId, readingId, cancellationToken).ConfigureAwait(false);
        if (reading is null)
        {
            return Refused(action, contractId);
        }

        reading.Confirm();
        if (!await contracts.TrySaveAsync(cancellationToken).ConfigureAwait(false))
        {
            return Refused(action, contractId);
        }

        logger.ReadingConfirmed(readingId, contractId, current.Id);
        return ChangeOutcome.Changed;
    }

    public async Task<ChangeOutcome> DismissPriceAlertAsync(Guid contractId, Guid alertId, CancellationToken cancellationToken)
    {
        const string action = "dismiss-price-alert";
        var (contract, outcome) = await guard.LoadAsync(contractId, action, cancellationToken).ConfigureAwait(false);
        if (contract is null)
        {
            return outcome;
        }

        if (!await contracts.DismissPriceAlertAsync(contractId, alertId, time.GetUtcNow(), cancellationToken).ConfigureAwait(false))
        {
            return Refused(action, contractId);
        }

        logger.PriceAlertDismissed(alertId, contractId, current.Id);
        return ChangeOutcome.Changed;
    }

    private ChangeOutcome Refused(string action, Guid contractId)
    {
        logger.ContractChangeRefused(current.Id, ChangeOutcome.NotFound, action, contractId);
        return ChangeOutcome.NotFound;
    }
}
