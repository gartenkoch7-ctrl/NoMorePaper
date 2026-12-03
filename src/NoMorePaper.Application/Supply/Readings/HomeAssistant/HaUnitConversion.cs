using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>Brings a sensor value into the unit of the meter. Pure logic.</summary>
public static class HaUnitConversion
{
    /// <param name="haUnit">The sensor's <c>unit_of_measurement</c>; none means "already in the meter's unit".</param>
    /// <returns>The value in the meter's unit, rounded to the stored places; <c>null</c> when the units do not fit (e.g. °C for a meter).</returns>
    public static decimal? ToMeterUnit(decimal value, string? haUnit, Unit meterUnit)
    {
        var unit = haUnit?.Trim();
        decimal? converted = (unit, meterUnit) switch
        {
            (null or "", _) => value,
            ("kWh", Unit.KilowattHour) or ("MWh", Unit.MegawattHour) or ("m³" or "m3", Unit.CubicMetre) => value,
            ("Wh", Unit.KilowattHour) or ("kWh", Unit.MegawattHour) or ("L" or "l", Unit.CubicMetre) => value / 1000m,
            ("MWh", Unit.KilowattHour) => value * 1000m,
            ("Wh", Unit.MegawattHour) => value / 1_000_000m,
            _ => null,
        };
        return converted is { } result ? decimal.Round(result, Reading.MaxDecimalPlaces, MidpointRounding.AwayFromZero) : null;
    }
}
