using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Supply.Readings;

/// <summary>
/// The meters and meter values of the contracts (<c>meters</c>, <c>readings</c>). A contract is visible to its owner,
/// or to everybody while it is not private (ADR-0023); a suggested contract has no readings yet.
/// </summary>
public interface IReadingStore
{
    /// <returns>The meter of the contract, or <c>null</c> when the contract or its meter does not exist or is not visible.</returns>
    Task<ContractMeter?> FindByContractAsync(Guid contractId, ReaderScope who, CancellationToken cancellationToken);

    /// <returns>The meter with this id, or <c>null</c> when it does not exist or its contract is not visible.</returns>
    Task<ContractMeter?> FindByMeterAsync(Guid meterId, ReaderScope who, CancellationToken cancellationToken);

    /// <summary>All values of the meter, oldest first, tracked so that <see cref="SaveAsync"/> writes changes to them.</summary>
    Task<IReadOnlyList<Reading>> ListAsync(Guid meterId, CancellationToken cancellationToken);

    /// <summary>Adds a value; written by <see cref="SaveAsync"/>.</summary>
    void Add(Reading reading);

    /// <summary>Writes the added and changed values.</summary>
    /// <returns>
    /// <c>false</c> when another writer stored a value for the same meter and day first; all pending changes are dropped
    /// and the caller starts again from <see cref="ListAsync"/>.
    /// </returns>
    Task<bool> SaveAsync(CancellationToken cancellationToken);
}
