namespace NoMorePaper.Domain.Supply;

/// <summary>
/// The one meter of a utility contract (ADR-0029: one meter and one supply point per contract). Its
/// <see cref="Reading"/>s are meter values; consumption is the difference between two of them. The unit never
/// changes, because the stored values are counted in it.
/// </summary>
public sealed class Meter
{
    /// <summary>Longest meter number kept, as printed on the meter or the bill.</summary>
    public const int MaxNumberLength = 40;

    /// <summary>Largest kWh per m³ accepted; natural gas has about 10 to 12.</summary>
    public const decimal MaxKilowattHoursPerCubicMetre = 20m;

    /// <summary>Most decimal places of the factor (stored as <c>numeric(8, 6)</c>).</summary>
    public const int FactorDecimalPlaces = 6;

    // For EF Core; every other path goes through Create.
    private Meter()
    {
    }

    /// <summary>Version 7 GUID.</summary>
    public Guid Id { get; private set; }

    /// <summary>The contract it belongs to; a contract has at most one meter.</summary>
    public Guid ContractId { get; private set; }

    /// <summary>The contract's commodity, which never changes; kept here so the meter checks its own factor.</summary>
    public Commodity Commodity { get; private set; }

    /// <summary>What it counts in; fits <see cref="Commodity"/> (<see cref="CommodityUnits.IsAllowed"/>).</summary>
    public Unit Unit { get; private set; }

    /// <summary>The meter number; <c>null</c> while not known.</summary>
    public string? Number { get; private set; }

    /// <summary>
    /// kWh per m³ for a gas meter counting m³ (calorific value × condition factor from the bill); <c>null</c> for
    /// every other meter and while not known.
    /// </summary>
    public decimal? KilowattHoursPerCubicMetre { get; private set; }

    /// <exception cref="ArgumentException">A value is invalid or the unit does not fit the commodity.</exception>
    public static Meter Create(Guid contractId, Commodity commodity, Unit unit, string? number, decimal? kilowattHoursPerCubicMetre, DateTimeOffset at)
    {
        if (contractId == Guid.Empty)
        {
            throw new ArgumentException("A meter belongs to a contract.", nameof(contractId));
        }

        CommodityUnits.Require(commodity, unit, nameof(unit));
        var meter = new Meter { Id = Guid.CreateVersion7(at.ToUniversalTime()), ContractId = contractId, Commodity = commodity, Unit = unit };
        meter.Change(number, kilowattHoursPerCubicMetre);
        return meter;
    }

    /// <summary>Sets meter number and conversion factor as an editor chose them.</summary>
    /// <exception cref="ArgumentException">A value is invalid, or a factor is given for a meter other than gas counting m³.</exception>
    public void Change(string? number, decimal? kilowattHoursPerCubicMetre)
    {
        var trimmed = string.IsNullOrWhiteSpace(number) ? null : number.Trim();
        if (trimmed is { Length: > MaxNumberLength })
        {
            throw new ArgumentException($"At most {MaxNumberLength} characters.", nameof(number));
        }

        if (kilowattHoursPerCubicMetre is { } factor
            && (Commodity != Commodity.Gas || Unit != Unit.CubicMetre
                || factor is <= 0m or > MaxKilowattHoursPerCubicMetre || decimal.Round(factor, FactorDecimalPlaces) != factor))
        {
            throw new ArgumentException("Only a gas meter counting m³ has a factor, above 0, at most 20, six decimal places.", nameof(kilowattHoursPerCubicMetre));
        }

        Number = trimmed;
        KilowattHoursPerCubicMetre = kilowattHoursPerCubicMetre;
    }

    /// <summary>A consumption counted by this meter in <paramref name="unit"/>, e.g. a gas meter's m³ in kWh.</summary>
    /// <returns><c>null</c> when it cannot be converted (gas without factor, or water into kWh).</returns>
    public decimal? ConsumptionIn(decimal consumption, Unit unit) =>
        UnitConversion.Convert(consumption, Unit, unit, KilowattHoursPerCubicMetre);
}
