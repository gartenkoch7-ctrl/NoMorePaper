namespace NoMorePaper.Application.Check24;

/// <summary>Which value of a <see cref="HandoffRequest"/> is not valid.</summary>
public enum HandoffProblem
{
    /// <summary>The commodity is unknown.</summary>
    Commodity,

    /// <summary>The yearly consumption is 0 or less, too large, or rounds to 0 kWh.</summary>
    Consumption,

    /// <summary>The unit is unknown or does not fit the commodity (e.g. electricity in m³).</summary>
    Unit,

    /// <summary>The given kWh per m³ is 0 or less, or above <see cref="Check24LinkBuilder.MaxKilowattHoursPerCubicMetre"/>.</summary>
    ConversionFactor,

    /// <summary>The postcode is not exactly five digits.</summary>
    PostalCode,
}
