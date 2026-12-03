namespace NoMorePaper.Domain.Supply;

/// <summary>
/// What a utility contract supplies (ADR-0029). Stored by name, so members may be added but never renamed.
/// </summary>
public enum Commodity
{
    /// <summary>Electricity, metered and billed in kWh.</summary>
    Electricity,

    /// <summary>Natural gas, metered in m³ (or kWh) and billed in kWh.</summary>
    Gas,

    /// <summary>Water, metered and billed in m³; it has no price comparison (local supplier).</summary>
    Water,

    /// <summary>District heating, metered and billed in kWh or MWh.</summary>
    DistrictHeating,
}
