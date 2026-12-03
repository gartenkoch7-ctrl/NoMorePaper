namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>The state of one sensor (<see cref="IHaClient.ReadAsync"/>).</summary>
/// <param name="Value">The number; set when <paramref name="Status"/> is <see cref="HaSensorStatus.Connected"/>.</param>
/// <param name="Unit">The sensor's <c>unit_of_measurement</c>, e.g. <c>kWh</c>; <c>null</c> when it has none.</param>
public sealed record HaSensorValue(HaSensorStatus Status, decimal? Value, string? Unit);
