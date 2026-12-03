using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Classification;
using NoMorePaper.Domain.Contracts;

namespace NoMorePaper.Application.Contracts;

/// <summary>A service, not a static helper: it reads the database and logs (AGENTS.md 2.6).</summary>
public sealed class ContractGuard(IContractStore contracts, ICurrentAccount current, ILogger<ContractGuard> logger) : IContractGuard
{
    public async Task<(UtilityContract? Contract, ChangeOutcome Outcome)> LoadAsync(Guid id, string action, CancellationToken cancellationToken)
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
