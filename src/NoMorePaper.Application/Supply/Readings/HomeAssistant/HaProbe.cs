namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>The sensors Home Assistant offers (<see cref="IHaClient.ListSensorsAsync"/>).</summary>
/// <param name="Sensors">Entity ids of sensors with a number, e.g. <c>sensor.power_meter</c>; empty unless <paramref name="Status"/> is <see cref="HaSensorStatus.Connected"/>.</param>
public sealed record HaProbe(HaSensorStatus Status, IReadOnlyList<string> Sensors);
