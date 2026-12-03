namespace NoMorePaper.Application.Cancellation;

/// <summary>
/// The sender of one letter: the account's sender address from the settings (<see cref="AccountAddresses.Sender"/>),
/// which the dialog may change for this letter, and a customer number. Personal data; never logged.
/// </summary>
/// <param name="Address">Name and address as they are written on the letter.</param>
/// <param name="CustomerNumber">The sender's customer number at the provider; <c>null</c> or empty when none.</param>
public sealed record SenderProfile(PostalAddress Address, string? CustomerNumber)
{
    /// <summary>Longest customer number kept.</summary>
    public const int MaxCustomerNumberLength = 64;

    /// <summary>Whether every value is within its limit.</summary>
    public bool IsWithinLimits => Address.IsWithinLimits && (CustomerNumber?.Length ?? 0) <= MaxCustomerNumberLength;

    /// <summary>The profile the settings give: their sender address without a customer number; empty when none is kept.</summary>
    public static SenderProfile From(AccountAddresses addresses)
    {
        ArgumentNullException.ThrowIfNull(addresses);
        return new SenderProfile(addresses.Sender ?? new PostalAddress(string.Empty, string.Empty, string.Empty, string.Empty), null);
    }

    public override string ToString() => nameof(SenderProfile);
}
