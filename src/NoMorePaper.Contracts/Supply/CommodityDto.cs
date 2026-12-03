using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Supply;

/// <summary>What a utility contract supplies (ADR-0029); serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CommodityDto>))]
public enum CommodityDto
{
    /// <summary>Electricity (Strom).</summary>
    Electricity,

    /// <summary>Natural gas (Gas).</summary>
    Gas,

    /// <summary>Water (Wasser); no price comparison.</summary>
    Water,

    /// <summary>District heating (Fernwärme).</summary>
    DistrictHeating,
}
