using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts;

/// <summary>
/// The utility contracts in the database (M6, ADR-0014, ADR-0023). A contract is visible when it is the viewer's own or
/// not private; so is a document on it (own or not private, not in the trash), so a private document of the owner
/// never shows on a shared contract. Every read filters by the viewer in SQL.
/// </summary>
public interface IContractStore
{
    /// <summary>Every contract <paramref name="viewerId"/> sees, with its meter, tariffs and readings, by provider.</summary>
    Task<IReadOnlyList<ContractBundle>> ListVisibleAsync(Guid viewerId, CancellationToken cancellationToken);

    /// <returns>One contract with its meter, tariffs and readings, or <c>null</c> if it does not exist or the viewer may not see it.</returns>
    Task<ContractBundle?> GetAsync(Guid contractId, Guid viewerId, CancellationToken cancellationToken);

    /// <summary>The documents on the contract the viewer may see, the newest link first.</summary>
    Task<IReadOnlyList<ContractDocumentView>> DocumentsAsync(Guid contractId, Guid viewerId, CancellationToken cancellationToken);

    /// <returns>The newest price increase of the contract that is not dismissed, or <c>null</c>.</returns>
    Task<PriceAlertView?> OpenPriceAlertAsync(Guid contractId, CancellationToken cancellationToken);

    /// <returns>The newest price increase of the contract, dismissed or older than the display window too: the letter is about the increase, not the hint.</returns>
    Task<PriceAlertView?> LatestPriceAlertAsync(Guid contractId, CancellationToken cancellationToken);

    /// <returns>The contract, tracked for <see cref="SaveAsync"/>, or <c>null</c> if it does not exist or the viewer may not see it.</returns>
    Task<UtilityContract?> FindAsync(Guid contractId, Guid viewerId, CancellationToken cancellationToken);

    /// <summary>Whether the contract has its meter yet.</summary>
    Task<bool> HasMeterAsync(Guid contractId, CancellationToken cancellationToken);

    /// <summary>Adds a contract with its meter; written by <see cref="SaveAsync"/>.</summary>
    Task AddAsync(UtilityContract contract, Meter meter, CancellationToken cancellationToken);

    /// <summary>Adds the meter of a contract that has none; written by <see cref="SaveAsync"/>.</summary>
    Task AddMeterAsync(Meter meter, CancellationToken cancellationToken);

    /// <summary>
    /// Removes a contract with everything on it (meter, readings, tariffs, links, the alerts' automatic special cancellations);
    /// its documents stay and get no suggestion for a contract again until put on one by hand. Written by <see cref="SaveAsync"/>.
    /// </summary>
    Task RemoveAsync(UtilityContract contract, CancellationToken cancellationToken);

    /// <summary>Puts a document the viewer may see on the contract; confirmed, as the viewer chose it. Written at once.</summary>
    Task<DocumentLinkResult> LinkDocumentAsync(Guid contractId, Guid documentId, Guid viewerId, DateTimeOffset at, CancellationToken cancellationToken);

    /// <summary>
    /// Takes a document off the contract, with what the recognition read from it and nobody checked (tariffs, bill values,
    /// the shown price alert and its automatic special cancellation); the recognition makes no suggestion for the
    /// document again until it is put on a contract by hand. Written at once.
    /// </summary>
    /// <returns><c>false</c> when it was not on it.</returns>
    Task<bool> UnlinkDocumentAsync(Guid contractId, Guid documentId, CancellationToken cancellationToken);

    /// <summary>
    /// Takes the document off whatever contract it is on, with the unchecked values read from it, for a document that
    /// changed hands; unlike <see cref="UnlinkDocumentAsync"/> it makes no block, the new owner's contracts are to be
    /// matched. Joins the caller's open transaction.
    /// </summary>
    /// <returns>Whether it was on a contract.</returns>
    Task<bool> ReleaseDocumentAsync(Guid documentId, bool documentIsShared, CancellationToken cancellationToken);

    /// <returns>The tariff, tracked for <see cref="SaveAsync"/>, or <c>null</c> if it is not one of the contract.</returns>
    Task<Tariff?> FindTariffAsync(Guid contractId, Guid tariffId, CancellationToken cancellationToken);

    /// <returns>The meter value, tracked for <see cref="SaveAsync"/>, or <c>null</c> if it is not one of the contract's meter.</returns>
    Task<Reading?> FindReadingAsync(Guid contractId, Guid readingId, CancellationToken cancellationToken);

    /// <summary>Hides a price alert of the contract; its special cancellation deadline stays. Written at once.</summary>
    /// <returns><c>false</c> when the contract has no such alert; one already hidden answers <c>true</c>.</returns>
    Task<bool> DismissPriceAlertAsync(Guid contractId, Guid alertId, DateTimeOffset at, CancellationToken cancellationToken);

    /// <summary>Confirms the documents the recognition proposed for the contract; they stay on it. Written by <see cref="SaveAsync"/>.</summary>
    Task ConfirmLinksAsync(Guid contractId, CancellationToken cancellationToken);

    /// <summary>Writes the tracked changes.</summary>
    Task SaveAsync(CancellationToken cancellationToken);

    /// <summary>Writes the tracked changes of a check; <c>false</c> when a row they change was deleted meanwhile (the next run of its document replaced it), nothing is written then. Only a deleted row is noticed, a value changed by someone else is overwritten. Not for a save after <see cref="RemoveAsync"/>.</summary>
    Task<bool> TrySaveAsync(CancellationToken cancellationToken);
}
