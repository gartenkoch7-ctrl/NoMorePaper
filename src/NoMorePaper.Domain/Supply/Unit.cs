namespace NoMorePaper.Domain.Supply;

/// <summary>A unit of a meter or a price (ADR-0029). Stored by name, so members may be added but never renamed.</summary>
public enum Unit
{
    /// <summary>Kilowatt hour (kWh).</summary>
    KilowattHour,

    /// <summary>Cubic metre (m³).</summary>
    CubicMetre,

    /// <summary>Megawatt hour (MWh), 1 000 kWh.</summary>
    MegawattHour,
}
