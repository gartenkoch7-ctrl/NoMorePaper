namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>What the last contact with Home Assistant found out about one sensor; stored by name, so members are never renamed.</summary>
public enum HaSensorStatus
{
    /// <summary>Not tried yet, or no sensor is assigned.</summary>
    NotChecked,

    /// <summary>Home Assistant answered and the sensor holds a number.</summary>
    Connected,

    /// <summary>Home Assistant did not answer (wrong address, off, network).</summary>
    Unreachable,

    /// <summary>Home Assistant refused the access token.</summary>
    Rejected,

    /// <summary>Home Assistant does not know the sensor.</summary>
    SensorMissing,

    /// <summary>The sensor has no number (unavailable, or a text) or one in a unit that does not fit the meter.</summary>
    NotANumber,

    /// <summary>The stored access token cannot be decrypted; it has to be entered again.</summary>
    TokenUnreadable,
}
