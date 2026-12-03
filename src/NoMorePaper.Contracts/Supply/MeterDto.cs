namespace NoMorePaper.Contracts.Supply;

/// <summary>The one meter of a contract.</summary>
/// <param name="Number">The meter number; <c>null</c> while not known.</param>
/// <param name="KilowattHoursPerCubicMetre">kWh per m³ of a gas meter counting m³; <c>null</c> otherwise or while not known.</param>
public sealed record MeterDto(Guid Id, UnitDto Unit, string? Number, decimal? KilowattHoursPerCubicMetre);
