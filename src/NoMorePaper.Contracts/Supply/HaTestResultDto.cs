namespace NoMorePaper.Contracts.Supply;

/// <summary>The answer to <c>POST /api/readings/home-assistant/test</c>.</summary>
/// <param name="Connection">Whether Home Assistant answered and accepted the token.</param>
/// <param name="Sensors">The sensors with a number that Home Assistant offers, to choose from.</param>
/// <param name="Mappings">The status of each assigned sensor.</param>
public sealed record HaTestResultDto(HaSensorStatusDto Connection, string[] Sensors, HaMappingStatusDto[] Mappings);
