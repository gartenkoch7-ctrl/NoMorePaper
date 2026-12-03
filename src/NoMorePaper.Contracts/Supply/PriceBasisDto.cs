using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Supply;

/// <summary>What a price is charged for; serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PriceBasisDto>))]
public enum PriceBasisDto
{
    /// <summary>Per unit consumed (working price).</summary>
    PerUnit,

    /// <summary>Per day (base price).</summary>
    PerDay,

    /// <summary>Per month (base price).</summary>
    PerMonth,

    /// <summary>Per year (base price).</summary>
    PerYear,
}
