using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Cancellation;
using NoMorePaper.Application.Security;
using NoMorePaper.Infrastructure.Accounts;
using NoMorePaper.Infrastructure.Persistence;

namespace NoMorePaper.Infrastructure.Cancellation;

/// <summary>
/// Keeps the addresses of an account in <c>account_postal_addresses</c>, both together as one secret encrypted with Data
/// Protection (<see cref="SecretPurposes.PostalAddress"/>, ADR-0015): no address is ever in the database in plain text. A
/// secret that cannot be read any more (key lost, damaged) counts as no addresses: the user enters them again.
/// </summary>
internal sealed class EfAccountAddressStore(AppDbContext db, ISecretProtector protector) : IAccountAddressStore
{
    public async Task<AccountAddresses> GetAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var row = await db.Set<AccountPostalAddressRow>().AsNoTracking()
            .SingleOrDefaultAsync(found => found.AccountId == accountId, cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            return AccountAddresses.None;
        }

        try
        {
            var stored = JsonSerializer.Deserialize<Stored>(protector.Unprotect(SecretPurposes.PostalAddress, row.Secret));
            return stored is null ? AccountAddresses.None : new AccountAddresses(stored.Sender?.ToAddress(), stored.SupplyPoint?.ToAddress());
        }
        catch (Exception exception) when (exception is SecretUnreadableException or JsonException)
        {
            return AccountAddresses.None;
        }
    }

    public async Task SaveAsync(Guid accountId, AccountAddresses addresses, DateTimeOffset at, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(addresses);
        var rows = db.Set<AccountPostalAddressRow>();
        var row = await rows.SingleOrDefaultAsync(found => found.AccountId == accountId, cancellationToken).ConfigureAwait(false);
        if (addresses is { Sender: null, SupplyPoint: null })
        {
            if (row is not null)
            {
                rows.Remove(row);
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            return;
        }

        var secret = protector.Protect(SecretPurposes.PostalAddress, JsonSerializer.Serialize(new Stored(Part.From(addresses.Sender), Part.From(addresses.SupplyPoint))));
        if (row is null)
        {
            rows.Add(new AccountPostalAddressRow { AccountId = accountId, Secret = secret, UpdatedAt = at.ToUniversalTime() });
        }
        else
        {
            row.Secret = secret;
            row.UpdatedAt = at.ToUniversalTime();
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private sealed record Stored(Part? Sender, Part? SupplyPoint)
    {
        public override string ToString() => nameof(Stored);
    }

    private sealed record Part(string Name, string Street, string PostalCode, string City)
    {
        public static Part? From(PostalAddress? address) => address is null ? null : new Part(address.Name, address.Street, address.PostalCode, address.City);

        public PostalAddress ToAddress() => new(Name ?? string.Empty, Street ?? string.Empty, PostalCode ?? string.Empty, City ?? string.Empty);

        public override string ToString() => nameof(Part);
    }
}
