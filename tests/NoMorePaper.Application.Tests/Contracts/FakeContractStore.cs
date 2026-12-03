using NoMorePaper.Application.Contracts;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Tests.Contracts;

/// <summary>Contracts in memory with the visibility rule of the real store: own, or not private.</summary>
internal sealed class FakeContractStore : IContractStore
{
    private readonly List<ContractBundle> _bundles = [];

    public int Saves { get; private set; }

    public Dictionary<Guid, DocumentLinkResult> LinkResults { get; } = [];

    public List<(Guid Contract, Guid Document)> Linked { get; } = [];

    public List<ContractDocumentView> Documents { get; } = [];

    public bool ConfirmedLinks { get; private set; }

    public bool MeterAdded { get; private set; }

    public bool HasMeter { get; set; } = true;

    public UtilityContract Add(UtilityContract contract, IReadOnlyList<Tariff>? tariffs = null)
    {
        _bundles.Add(new ContractBundle(contract, null, tariffs ?? [], []));
        return contract;
    }

    /// <summary>A contract with its meter, tariffs and readings as they are (for the notes and the integration list).</summary>
    public void AddBundle(ContractBundle bundle) => _bundles.Add(bundle);

    /// <summary>The announced price increase every contract answers with, if any.</summary>
    public PriceAlertView? PriceAlert { get; set; }

    public IReadOnlyList<UtilityContract> Contracts => [.. _bundles.Select(bundle => bundle.Contract)];

    public Task<IReadOnlyList<ContractBundle>> ListVisibleAsync(Guid viewerId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ContractBundle>>([.. _bundles.Where(bundle => Sees(bundle.Contract, viewerId))]);

    public Task<ContractBundle?> GetAsync(Guid contractId, Guid viewerId, CancellationToken cancellationToken) =>
        Task.FromResult(_bundles.FirstOrDefault(bundle => bundle.Contract.Id == contractId && Sees(bundle.Contract, viewerId)));

    public Task<IReadOnlyList<ContractDocumentView>> DocumentsAsync(Guid contractId, Guid viewerId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ContractDocumentView>>([.. Documents]);

    public PriceAlertView? DismissedPriceAlert { get; set; }

    public Task<PriceAlertView?> LatestPriceAlertAsync(Guid contractId, CancellationToken cancellationToken) =>
        Task.FromResult(PriceAlert ?? DismissedPriceAlert);

    public Task<PriceAlertView?> OpenPriceAlertAsync(Guid contractId, CancellationToken cancellationToken) =>
        Task.FromResult(PriceAlert);

    public Task<UtilityContract?> FindAsync(Guid contractId, Guid viewerId, CancellationToken cancellationToken) =>
        Task.FromResult(_bundles.Select(bundle => bundle.Contract).FirstOrDefault(contract => contract.Id == contractId && Sees(contract, viewerId)));

    public Task<bool> HasMeterAsync(Guid contractId, CancellationToken cancellationToken) => Task.FromResult(HasMeter);

    public Task AddAsync(UtilityContract contract, Meter meter, CancellationToken cancellationToken)
    {
        _bundles.Add(new ContractBundle(contract, meter, [], []));
        return Task.CompletedTask;
    }

    public Task AddMeterAsync(Meter meter, CancellationToken cancellationToken)
    {
        MeterAdded = true;
        return Task.CompletedTask;
    }

    public Task RemoveAsync(UtilityContract contract, CancellationToken cancellationToken)
    {
        _bundles.RemoveAll(bundle => bundle.Contract == contract);
        return Task.CompletedTask;
    }

    public Task<DocumentLinkResult> LinkDocumentAsync(Guid contractId, Guid documentId, Guid viewerId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var result = LinkResults.GetValueOrDefault(documentId, DocumentLinkResult.Linked);
        if (result == DocumentLinkResult.Linked)
        {
            Linked.Add((contractId, documentId));
        }

        return Task.FromResult(result);
    }

    public Task<bool> UnlinkDocumentAsync(Guid contractId, Guid documentId, CancellationToken cancellationToken) =>
        Task.FromResult(Linked.RemoveAll(link => link == (contractId, documentId)) > 0);

    /// <summary>What the last release was told about the document: whether it is shared after the hand-over.</summary>
    public bool? ReleasedAsShared { get; private set; }

    public Task<bool> ReleaseDocumentAsync(Guid documentId, bool documentIsShared, CancellationToken cancellationToken)
    {
        ReleasedAsShared = documentIsShared;
        return Task.FromResult(Linked.RemoveAll(link => link.Document == documentId) > 0);
    }

    public Task<Tariff?> FindTariffAsync(Guid contractId, Guid tariffId, CancellationToken cancellationToken) =>
        Task.FromResult(_bundles.Where(bundle => bundle.Contract.Id == contractId).SelectMany(bundle => bundle.Tariffs).FirstOrDefault(tariff => tariff.Id == tariffId));

    public Task<Reading?> FindReadingAsync(Guid contractId, Guid readingId, CancellationToken cancellationToken) =>
        Task.FromResult(_bundles.Where(bundle => bundle.Contract.Id == contractId).SelectMany(bundle => bundle.Readings).FirstOrDefault(reading => reading.Id == readingId));

    /// <summary>The alerts that can be dismissed, by contract.</summary>
    public List<(Guid Contract, Guid Alert)> Alerts { get; } = [];

    public List<Guid> Dismissed { get; } = [];

    public Task<bool> DismissPriceAlertAsync(Guid contractId, Guid alertId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        if (!Alerts.Contains((contractId, alertId)))
        {
            return Task.FromResult(false);
        }

        Dismissed.Add(alertId);
        return Task.FromResult(true);
    }

    public Task ConfirmLinksAsync(Guid contractId, CancellationToken cancellationToken)
    {
        ConfirmedLinks = true;
        return Task.CompletedTask;
    }

    /// <summary>Makes <see cref="TrySaveAsync"/> report a row lost to a newer run.</summary>
    public bool SaveConflicts { get; set; }

    public Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        if (SaveConflicts)
        {
            return Task.FromResult(false);
        }

        Saves++;
        return Task.FromResult(true);
    }

    public Task SaveAsync(CancellationToken cancellationToken)
    {
        Saves++;
        return Task.CompletedTask;
    }

    private static bool Sees(UtilityContract contract, Guid viewerId) => contract.OwnerId == viewerId || !contract.IsPrivate;
}
