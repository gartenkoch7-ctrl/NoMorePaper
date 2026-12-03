namespace NoMorePaper.Domain.Supply;

/// <summary>Which units a commodity's meters and prices may use.</summary>
public static class CommodityUnits
{
    /// <summary>
    /// Electricity kWh; gas m³ or kWh (a gas meter counts m³, the price is per kWh); water m³; district heating
    /// kWh or MWh.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The commodity is unknown.</exception>
    public static bool IsAllowed(Commodity commodity, Unit unit) => commodity switch
    {
        Commodity.Electricity => unit == Unit.KilowattHour,
        Commodity.Gas => unit is Unit.CubicMetre or Unit.KilowattHour,
        Commodity.Water => unit == Unit.CubicMetre,
        Commodity.DistrictHeating => unit is Unit.KilowattHour or Unit.MegawattHour,
        _ => throw new ArgumentOutOfRangeException(nameof(commodity), commodity, "Unknown commodity."),
    };

    /// <summary>The usual unit of a price per unit: kWh for energy, m³ for water.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The commodity is unknown.</exception>
    public static Unit PriceUnit(Commodity commodity) => commodity switch
    {
        Commodity.Electricity or Commodity.Gas or Commodity.DistrictHeating => Unit.KilowattHour,
        Commodity.Water => Unit.CubicMetre,
        _ => throw new ArgumentOutOfRangeException(nameof(commodity), commodity, "Unknown commodity."),
    };

    /// <exception cref="ArgumentException">The commodity or the unit is unknown, or the unit does not fit the commodity.</exception>
    public static void Require(Commodity commodity, Unit unit, string parameterName)
    {
        if (!Enum.IsDefined(unit) || !IsAllowed(commodity, unit))
        {
            throw new ArgumentException($"{unit} does not fit {commodity}.", parameterName);
        }
    }
}
