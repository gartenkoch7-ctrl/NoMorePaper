using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>A contract with a meter and the Home Assistant sensor assigned to it, if any.</summary>
/// <param name="Sensor">Entity id of the sensor; <c>null</c> while none is assigned.</param>
/// <param name="CheckedAt">The last contact for this sensor; <c>null</c> when there was none.</param>
public sealed record HaMapping(
    Guid ContractId, Guid MeterId, string Provider, Commodity Commodity, Unit Unit, string? Sensor, HaSensorStatus Status, DateTimeOffset? CheckedAt);
