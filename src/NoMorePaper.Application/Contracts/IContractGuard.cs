using NoMorePaper.Application.Classification;
using NoMorePaper.Domain.Contracts;

namespace NoMorePaper.Application.Contracts;

/// <summary>
/// The checks before a change to a contract, in the order every such use case needs: the account still exists, sees
/// the contract (else "not found", so a private contract stays hidden) and is its owner (else "forbidden").
/// </summary>
public interface IContractGuard
{
    /// <param name="id">The contract.</param>
    /// <param name="action">Fixed word for the log, e.g. <c>confirm</c>.</param>
    /// <returns>The tracked contract and <see cref="ChangeOutcome.Changed"/>, or <c>null</c> and the refusal (logged).</returns>
    Task<(UtilityContract? Contract, ChangeOutcome Outcome)> LoadAsync(Guid id, string action, CancellationToken cancellationToken);
}
