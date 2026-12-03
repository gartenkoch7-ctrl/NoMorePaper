namespace NoMorePaper.Contracts.Supply;

/// <summary>A contract with a meter and the Home Assistant sensor assigned to it.</summary>
/// <param name="Sensor">Entity id such as <c>sensor.power_meter</c>; <c>null</c> while none is assigned.</param>
/// <param name="CheckedAt">The last contact for this sensor; <c>null</c> when there was none.</param>
public sealed record HaMappingDto(
    Guid ContractId, string Provider, CommodityDto Commodity, string? Sensor, HaSensorStatusDto Status, DateTimeOffset? CheckedAt);
