using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Contracts.Check24;

/// <summary>
/// Body of <c>POST /api/check24/link</c>: the values the dialog shows. Sent in the body, never in the URL, so the
/// postcode does not end up in request logs. Every property must be present (an unknown one as <c>null</c>).
/// </summary>
/// <param name="YearlyConsumption">Consumption of one year in <paramref name="ConsumptionUnit"/>; <c>null</c> while unknown.</param>
/// <param name="ConsumptionUnit">kWh, or m³ for gas (converted to kWh).</param>
/// <param name="PostalCode">Postcode of the supply point; <c>null</c> while unknown.</param>
/// <param name="KilowattHoursPerCubicMetre">Calorific value × condition factor from the gas bill; <c>null</c> when not known.</param>
public sealed record PriceComparisonRequestDto(
    CommodityDto Commodity,
    decimal? YearlyConsumption,
    UnitDto ConsumptionUnit,
    string? PostalCode,
    decimal? KilowattHoursPerCubicMetre);
