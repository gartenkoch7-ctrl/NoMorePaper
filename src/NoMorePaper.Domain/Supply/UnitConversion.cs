namespace NoMorePaper.Domain.Supply;

/// <summary>Converts amounts between units, e.g. a gas meter's m³ into the kWh its price is given in.</summary>
public static class UnitConversion
{
    /// <summary>Kilowatt hours in one megawatt hour.</summary>
    public const decimal KilowattHoursPerMegawattHour = 1000m;

    /// <summary>
    /// <paramref name="value"/> in <paramref name="to"/>. kWh and MWh convert by 1 000; m³ and kWh only with
    /// <paramref name="kilowattHoursPerCubicMetre"/> (a gas meter's calorific value × condition factor from the bill).
    /// </summary>
    /// <returns>The converted amount, or <c>null</c> when the units cannot be converted with what is known.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The factor is not positive.</exception>
    public static decimal? Convert(decimal value, Unit from, Unit to, decimal? kilowattHoursPerCubicMetre = null)
    {
        if (kilowattHoursPerCubicMetre is <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(kilowattHoursPerCubicMetre), kilowattHoursPerCubicMetre, "Must be positive.");
        }

        if (from == to)
        {
            return value;
        }

        var kilowattHours = ToKilowattHours(value, from, kilowattHoursPerCubicMetre);
        return kilowattHours is null ? null : FromKilowattHours(kilowattHours.Value, to, kilowattHoursPerCubicMetre);
    }

    private static decimal? ToKilowattHours(decimal value, Unit unit, decimal? factor) => unit switch
    {
        Unit.KilowattHour => value,
        Unit.MegawattHour => value * KilowattHoursPerMegawattHour,
        Unit.CubicMetre => factor is null ? null : value * factor.Value,
        _ => null,
    };

    private static decimal? FromKilowattHours(decimal kilowattHours, Unit unit, decimal? factor) => unit switch
    {
        Unit.KilowattHour => kilowattHours,
        Unit.MegawattHour => kilowattHours / KilowattHoursPerMegawattHour,
        Unit.CubicMetre => factor is null ? null : kilowattHours / factor.Value,
        _ => null,
    };
}
