namespace NoMorePaper.Domain.Supply;

/// <summary>What a <see cref="PriceComponent"/> is charged for. Stored by name, so members may be added but never renamed.</summary>
public enum PriceBasis
{
    /// <summary>Per unit consumed: the working price (Arbeitspreis), e.g. 0.312 EUR per kWh.</summary>
    PerUnit,

    /// <summary>Per day: a base price (Grundpreis).</summary>
    PerDay,

    /// <summary>Per month: a base price, e.g. 14.50 EUR per month.</summary>
    PerMonth,

    /// <summary>Per year: a base price.</summary>
    PerYear,
}
