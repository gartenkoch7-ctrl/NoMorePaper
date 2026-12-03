using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Supply;

/// <summary>Unit of a meter or a price; serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<UnitDto>))]
public enum UnitDto
{
    /// <summary>kWh.</summary>
    KilowattHour,

    /// <summary>m³.</summary>
    CubicMetre,

    /// <summary>MWh.</summary>
    MegawattHour,
}
