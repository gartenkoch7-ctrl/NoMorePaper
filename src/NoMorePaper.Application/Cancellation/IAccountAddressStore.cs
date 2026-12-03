namespace NoMorePaper.Application.Cancellation;

/// <summary>
/// The addresses of an account (table <c>account_postal_addresses</c>, one row per account). The Infrastructure encrypts
/// them with Data Protection (ADR-0015); nothing of them is ever logged.
/// </summary>
public interface IAccountAddressStore
{
    /// <returns>The addresses; <see cref="AccountAddresses.None"/> when none are stored or they cannot be read any more.</returns>
    Task<AccountAddresses> GetAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>Replaces the addresses; two empty ones remove the row.</summary>
    Task SaveAsync(Guid accountId, AccountAddresses addresses, DateTimeOffset at, CancellationToken cancellationToken);
}
