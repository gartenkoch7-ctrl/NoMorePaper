namespace NoMorePaper.Application.Contracts;

/// <summary>Works a <see cref="ContractView"/> out of a stored contract. Pure logic.</summary>
public static class ContractViews
{
    /// <param name="viewerId">The account looking; only the owner may edit (ADR-0023).</param>
    /// <param name="today">The day "current" and "next" are counted from.</param>
    public static ContractView Of(ContractBundle bundle, Guid viewerId, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(bundle);

        // Where two periods overlap the one that began last is the one that applies.
        var tariff = bundle.Tariffs.Where(candidate => candidate.IsValidOn(today)).OrderByDescending(candidate => candidate.ValidFrom).FirstOrDefault();
        var contract = bundle.Contract;
        return new ContractView(contract, bundle.Meter, contract.OwnerId == viewerId, tariff, contract.NextCancellation(today));
    }
}
