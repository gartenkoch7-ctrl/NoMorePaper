using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Check24;

/// <summary>
/// What the CHECK24 dialog asks a link for (ADR-0029). It carries only what may leave the own network after the user
/// confirms: commodity, yearly consumption and postcode. Provider, tariff, price, contract number and names have no
/// place here on purpose, so they cannot end up in the address.
/// </summary>
/// <param name="YearlyConsumption">Consumption of one year in <paramref name="ConsumptionUnit"/>; <c>null</c> while unknown.</param>
/// <param name="ConsumptionUnit">Unit of <paramref name="YearlyConsumption"/>; gas may come in m³ and is converted to kWh.</param>
/// <param name="PostalCode">Postcode of the supply point; <c>null</c> or blank while unknown.</param>
/// <param name="KilowattHoursPerCubicMetre">
/// Calorific value × condition factor from the gas bill; <c>null</c> when not known (then
/// <see cref="Check24LinkBuilder.ApproximateKilowattHoursPerCubicMetre"/> is used and the result says so).
/// </param>
public sealed record HandoffRequest(
    Commodity Commodity,
    decimal? YearlyConsumption,
    Unit ConsumptionUnit,
    string? PostalCode,
    decimal? KilowattHoursPerCubicMetre = null);
