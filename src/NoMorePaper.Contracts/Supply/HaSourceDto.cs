namespace NoMorePaper.Contracts.Supply;

/// <summary>Home Assistant as a meter source of the signed-in account (<c>GET /api/readings/home-assistant</c>); never the access token.</summary>
/// <param name="Address">Address of Home Assistant; <c>null</c> while none is set up.</param>
/// <param name="HasToken">An access token is stored; it is never sent back.</param>
public sealed record HaSourceDto(string? Address, bool HasToken, HaMappingDto[] Mappings);
