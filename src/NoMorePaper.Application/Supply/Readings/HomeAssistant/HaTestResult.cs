namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>The result of "test the connection".</summary>
/// <param name="Connection">Whether Home Assistant answered and accepted the token.</param>
/// <param name="Sensors">The sensors with a number Home Assistant offers, to choose from.</param>
/// <param name="Mappings">The status of each assigned sensor, by contract.</param>
public sealed record HaTestResult(HaSensorStatus Connection, IReadOnlyList<string> Sensors, IReadOnlyDictionary<Guid, HaSensorStatus> Mappings);
