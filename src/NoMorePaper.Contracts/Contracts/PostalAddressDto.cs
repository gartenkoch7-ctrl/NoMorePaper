namespace NoMorePaper.Contracts.Contracts;

/// <summary>A postal address; stored encrypted per account, never logged.</summary>
/// <param name="Name">Name as it is written on a letter.</param>
/// <param name="Street">Street and house number.</param>
public sealed record PostalAddressDto(string Name, string Street, string PostalCode, string City);
