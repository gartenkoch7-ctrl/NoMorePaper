namespace NoMorePaper.Application.Cancellation;

/// <summary>
/// An account's addresses (ADR-0029): the sender of cancellation letters and the supply point, where the meters are.
/// </summary>
/// <param name="Sender">Sender of letters; <c>null</c> while not set.</param>
/// <param name="SupplyPoint">The supply point; <c>null</c> when it is the sender's address.</param>
public sealed record AccountAddresses(PostalAddress? Sender, PostalAddress? SupplyPoint)
{
    public static AccountAddresses None { get; } = new(null, null);

    /// <summary>
    /// The postcode a price comparison needs: the supply point's, else the sender's; <c>null</c> when neither is set or
    /// the postcode is empty.
    /// </summary>
    public string? SupplyPostalCode
    {
        get
        {
            var code = (SupplyPoint ?? Sender)?.PostalCode;
            return string.IsNullOrWhiteSpace(code) ? null : code.Trim();
        }
    }

    public override string ToString() => nameof(AccountAddresses);
}
