using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Classification;

namespace NoMorePaper.Application.Cancellation;

/// <summary>
/// The signed-in account reads and changes its own addresses (ADR-0029): the sender of cancellation letters and the
/// supply point. Everyone's own only; there is no way to read another account's. Also the way the price comparison, the
/// contracts and the Home Assistant output get the supply point's postcode (<see cref="SupplyPostalCodeAsync"/>).
/// </summary>
public sealed class AccountAddressSettings(IAccountAddressStore store, ICurrentAccount current, TimeProvider time, ILogger<AccountAddressSettings> logger)
{
    public async Task<AccountAddresses> GetAsync(CancellationToken cancellationToken)
    {
        var addresses = await store.GetAsync(current.Id, cancellationToken).ConfigureAwait(false);
        logger.AddressesRead(current.Id);
        return addresses;
    }

    /// <summary>The postcode of the supply point (the sender's when there is none); <c>null</c> while none is set.</summary>
    public async Task<string?> SupplyPostalCodeAsync(CancellationToken cancellationToken) =>
        (await store.GetAsync(current.Id, cancellationToken).ConfigureAwait(false)).SupplyPostalCode;

    /// <summary>Replaces the addresses; an address with no value at all counts as not set.</summary>
    public async Task<ChangeOutcome> SaveAsync(AccountAddresses addresses, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(addresses);
        if (!await current.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            return ChangeOutcome.AccountGone;
        }

        if (addresses.Sender is { IsWithinLimits: false } || addresses.SupplyPoint is { IsWithinLimits: false })
        {
            logger.AddressesRefused(current.Id);
            return ChangeOutcome.Invalid;
        }

        var kept = new AccountAddresses(Trimmed(addresses.Sender), Trimmed(addresses.SupplyPoint));
        await store.SaveAsync(current.Id, kept, time.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        logger.AddressesSaved(current.Id, kept.Sender is not null, kept.SupplyPoint is not null);
        return ChangeOutcome.Changed;
    }

    private static PostalAddress? Trimmed(PostalAddress? address) => address is null || address.IsEmpty
        ? null
        : new PostalAddress(address.Name.Trim(), address.Street.Trim(), address.PostalCode.Trim(), address.City.Trim());
}
