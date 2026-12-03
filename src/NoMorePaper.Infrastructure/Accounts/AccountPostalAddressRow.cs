namespace NoMorePaper.Infrastructure.Accounts;

/// <summary>
/// A row of <c>account_postal_addresses</c>: an account's sender and supply point address for cancellation letters
/// and the postcode of a price comparison (ADR-0029). Encrypted with Data Protection (purpose
/// <c>SecretPurposes.PostalAddress</c>, ADR-0015); never in plain text, never logged. An account without a row has
/// none. Goes with the account.
/// </summary>
internal sealed class AccountPostalAddressRow
{
    public Guid AccountId { get; set; }

    /// <summary>The addresses, encrypted together.</summary>
    public byte[] Secret { get; set; } = [];

    public DateTimeOffset UpdatedAt { get; set; }
}
