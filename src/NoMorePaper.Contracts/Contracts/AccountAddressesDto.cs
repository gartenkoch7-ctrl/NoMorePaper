namespace NoMorePaper.Contracts.Contracts;

/// <summary>An account's addresses in the settings (ADR-0029): sender of cancellation letters and the supply point.</summary>
/// <param name="Sender">Sender of letters; <c>null</c> while not set.</param>
/// <param name="SupplyPoint">Where the meters are (its postcode goes to a confirmed price comparison); <c>null</c> when it is the sender's.</param>
public sealed record AccountAddressesDto(PostalAddressDto? Sender, PostalAddressDto? SupplyPoint);
