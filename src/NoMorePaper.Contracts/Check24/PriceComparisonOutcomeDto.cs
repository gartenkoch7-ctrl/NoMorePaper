using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Check24;

/// <summary>What became of a price comparison request; serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PriceComparisonOutcomeDto>))]
public enum PriceComparisonOutcomeDto
{
    /// <summary>The comparison opens filled in with commodity, yearly consumption and postcode.</summary>
    Prefilled,

    /// <summary>Consumption or postcode is missing: the empty comparison opens, the values are entered there by hand.</summary>
    Fallback,

    /// <summary>Water and district heating have no comparison; there is no address.</summary>
    NoComparison,

    /// <summary>A given value is not valid (see the problem); there is no address.</summary>
    Invalid,
}
