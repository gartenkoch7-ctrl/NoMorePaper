using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Classification;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts;

/// <summary>
/// The owner of a contract changes it: edits its values, confirms a suggestion, ends it or throws a suggestion away
/// (ADR-0014). Somebody who may not see the contract gets "not found", one who sees it but is not the owner
/// "forbidden"; a value the domain refuses is "invalid", a step the state does not allow "conflict".
/// </summary>
public sealed class ChangeContract(IContractStore contracts, ICurrentAccount current, TimeProvider time, ILogger<ChangeContract> logger)
{
    public async Task<ChangeOutcome> EditAsync(Guid id, ContractEdit edit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(edit);
        var (contract, outcome) = await ContractGuard.LoadAsync(contracts, current, logger, id, "edit-contract", cancellationToken).ConfigureAwait(false);
        if (contract is null)
        {
            return outcome;
        }

        try
        {
            edit.ApplyTo(contract, time.GetUtcNow());
        }
        catch (ArgumentException)
        {
            // Never saved: the scoped context ends with the request and drops what was set so far.
            return Refused(ChangeOutcome.Invalid, "edit-contract", id);
        }

        await contracts.SaveAsync(cancellationToken).ConfigureAwait(false);
        logger.ContractChanged(id, current.Id);
        return ChangeOutcome.Changed;
    }

    /// <summary>Confirms a suggested contract; it gets its meter if the suggestion came without one, and the documents proposed for it stay.</summary>
    public async Task<ChangeOutcome> ConfirmAsync(Guid id, CancellationToken cancellationToken)
    {
        var (contract, outcome) = await ContractGuard.LoadAsync(contracts, current, logger, id, "confirm-contract", cancellationToken).ConfigureAwait(false);
        if (contract is null)
        {
            return outcome;
        }

        var now = time.GetUtcNow();
        if (!Try(() => contract.Confirm(now)))
        {
            return Refused(ChangeOutcome.Conflict, "confirm-contract", id);
        }

        if (!await contracts.HasMeterAsync(id, cancellationToken).ConfigureAwait(false))
        {
            await contracts.AddMeterAsync(
                Meter.Create(id, contract.Commodity, ContractEdit.MeterUnit(contract.Commodity), null, null, now), cancellationToken).ConfigureAwait(false);
        }

        await contracts.ConfirmLinksAsync(id, cancellationToken).ConfigureAwait(false);
        await contracts.SaveAsync(cancellationToken).ConfigureAwait(false);
        logger.ContractConfirmed(id, current.Id);
        return ChangeOutcome.Changed;
    }

    /// <summary>Ends an active contract with <paramref name="lastDay"/>; it is kept with its documents and history.</summary>
    public async Task<ChangeOutcome> EndAsync(Guid id, DateOnly lastDay, CancellationToken cancellationToken)
    {
        var (contract, outcome) = await ContractGuard.LoadAsync(contracts, current, logger, id, "end-contract", cancellationToken).ConfigureAwait(false);
        if (contract is null)
        {
            return outcome;
        }

        // Ending before it began makes no sense; a start unknown cannot be checked.
        if (contract.Term is { } term && lastDay < term.Start)
        {
            return Refused(ChangeOutcome.Invalid, "end-contract", id);
        }

        if (!Try(() => contract.End(lastDay, time.GetUtcNow())))
        {
            return Refused(ChangeOutcome.Conflict, "end-contract", id);
        }

        await contracts.SaveAsync(cancellationToken).ConfigureAwait(false);
        logger.ContractEnded(id, current.Id);
        return ChangeOutcome.Changed;
    }

    /// <summary>Throws a suggested contract away; a confirmed one is ended, never deleted.</summary>
    public async Task<ChangeOutcome> DiscardAsync(Guid id, CancellationToken cancellationToken)
    {
        var (contract, outcome) = await ContractGuard.LoadAsync(contracts, current, logger, id, "discard-contract", cancellationToken).ConfigureAwait(false);
        if (contract is null)
        {
            return outcome;
        }

        if (contract.State != ContractState.Suggested)
        {
            return Refused(ChangeOutcome.Conflict, "discard-contract", id);
        }

        await contracts.RemoveAsync(contract, cancellationToken).ConfigureAwait(false);
        await contracts.SaveAsync(cancellationToken).ConfigureAwait(false);
        logger.ContractDiscarded(id, current.Id);
        return ChangeOutcome.Changed;
    }

    private static bool Try(Action step)
    {
        try
        {
            step();
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private ChangeOutcome Refused(ChangeOutcome outcome, string action, Guid id)
    {
        logger.ContractChangeRefused(current.Id, outcome, action, id);
        return outcome;
    }
}
