namespace NoMorePaper.Contracts.Supply;

/// <summary>Assigns a sensor to a contract's meter (<c>PUT /api/readings/home-assistant/mappings/{contractId}</c>).</summary>
/// <param name="Sensor">Entity id; <c>null</c> or empty removes the assignment.</param>
public sealed record HaMappingSaveDto(string? Sensor);
