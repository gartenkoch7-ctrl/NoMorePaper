using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Classification;
using NoMorePaper.Domain.Contracts;

namespace NoMorePaper.Application.Contracts;

/// <summary>
/// The checks before a change to a contract, in the order every such use case needs: the account still exists, sees
/// the contract (else "not found", so a private contract stays hidden) and is its owner (else "forbidden").
/// </summary>
internal static class ContractGuard
{
    /// <param name="action">Fixed word for the log, e.g. <c>confirm</c>.</param>
    /// <returns>The tracked contract and <see cref="ChangeOutcome.Changed"/>, or <c>null</c> and the refusal (logged).</returns>
    public static async Task<(UtilityContract? Contract, ChangeOutcome Outcome)> LoadAsync(
        IContractStore contracts, ICurrentAccount current, ILogger logger, Guid id, string action, CancellationToken cancellationToken)
    {
        if (!await current.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            logger.AccountGone(current.Id, action);
            return (null, ChangeOutcome.AccountGone);
        }

        var contract = await contracts.FindAsync(id, current.Id, cancellationToken).ConfigureAwait(false);
        var outcome = contract is null ? ChangeOutcome.NotFound
            : contract.OwnerId != current.Id ? ChangeOutcome.Forbidden
            : ChangeOutcome.Changed;
        if (outcome == ChangeOutcome.Changed)
        {
            return (contract, outcome);
        }

        logger.ContractChangeRefused(current.Id, outcome, action, id);
        return (null, outcome);
    }
}
