using NoMorePaper.Application.Contracts;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Tests.Supply.History;

/// <summary>One contract for the history: visible to its owner, to others only while it is not private. Reads only.</summary>
internal sealed class FakeHistoryStore(HistoryData data) : IContractStore
{
    public Task<ContractBundle?> GetAsync(Guid contractId, Guid viewerId, CancellationToken cancellationToken) =>
        Task.FromResult(
            contractId == data.Contract.Id && (!data.Contract.IsPrivate || viewerId == data.Owner) ? data.Bundle : null);

    public Task<IReadOnlyList<ContractBundle>> ListVisibleAsync(Guid viewerId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<ContractDocumentView>> DocumentsAsync(Guid contractId, Guid viewerId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<PriceAlertView?> LatestPriceAlertAsync(Guid contractId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<PriceAlertView?> OpenPriceAlertAsync(Guid contractId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<UtilityContract?> FindAsync(Guid contractId, Guid viewerId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<bool> HasMeterAsync(Guid contractId, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task AddAsync(UtilityContract contract, Meter meter, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task AddMeterAsync(Meter meter, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task RemoveAsync(UtilityContract contract, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<DocumentLinkResult> LinkDocumentAsync(
        Guid contractId, Guid documentId, Guid viewerId, DateTimeOffset at, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<bool> UnlinkDocumentAsync(Guid contractId, Guid documentId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<bool> ReleaseDocumentAsync(Guid documentId, bool documentIsShared, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<Tariff?> FindTariffAsync(Guid contractId, Guid tariffId, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<Reading?> FindReadingAsync(Guid contractId, Guid readingId, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<bool> DismissPriceAlertAsync(Guid contractId, Guid alertId, DateTimeOffset at, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task ConfirmLinksAsync(Guid contractId, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task SaveAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<bool> TrySaveAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
}
