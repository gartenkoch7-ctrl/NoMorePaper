using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Supply;

/// <summary>What the last contact with Home Assistant found out about a sensor. Serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HaSensorStatusDto>))]
public enum HaSensorStatusDto
{
    /// <summary>Not tried yet, or no sensor is assigned.</summary>
    NotChecked,

    /// <summary>Home Assistant answered and the sensor holds a number.</summary>
    Connected,

    /// <summary>Home Assistant did not answer.</summary>
    Unreachable,

    /// <summary>Home Assistant refused the access token.</summary>
    Rejected,

    /// <summary>Home Assistant does not know the sensor.</summary>
    SensorMissing,

    /// <summary>The sensor has no number, or one in a unit that does not fit.</summary>
    NotANumber,

    /// <summary>The stored access token cannot be decrypted; enter it again.</summary>
    TokenUnreadable,
}
