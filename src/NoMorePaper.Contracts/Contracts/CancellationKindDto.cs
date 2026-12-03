using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Contracts;

/// <summary>Which fixed template a cancellation letter uses (ADR-0029); serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CancellationKindDto>))]
public enum CancellationKindDto
{
    /// <summary>Ordinary cancellation at the end of the term (ordentliche Kündigung).</summary>
    Ordinary,

    /// <summary>Special cancellation because of a price increase (Sonderkündigung).</summary>
    PriceIncrease,

    /// <summary>Cancellation because of moving house (Umzug).</summary>
    Relocation,
}
