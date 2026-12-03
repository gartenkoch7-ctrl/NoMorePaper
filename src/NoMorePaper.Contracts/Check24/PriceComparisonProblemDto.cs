using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Check24;

/// <summary>Which value of a price comparison request is not valid; serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PriceComparisonProblemDto>))]
public enum PriceComparisonProblemDto
{
    /// <summary>The commodity is unknown.</summary>
    Commodity,

    /// <summary>The yearly consumption is not above 0 or implausibly large.</summary>
    Consumption,

    /// <summary>The unit does not fit the commodity.</summary>
    Unit,

    /// <summary>The kWh per m³ from the bill is not plausible.</summary>
    ConversionFactor,

    /// <summary>The postcode is not exactly five digits.</summary>
    PostalCode,
}
