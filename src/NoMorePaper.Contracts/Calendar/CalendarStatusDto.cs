using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Calendar;

/// <summary>State of the signed-in account's iCloud calendar; serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CalendarStatusDto>))]
public enum CalendarStatusDto
{
    /// <summary>No calendar connected.</summary>
    NotConnected,

    /// <summary>Connected; the last sync worked.</summary>
    Ok,

    /// <summary>iCloud refused the password (e.g. revoked); nothing is synced until a new one is entered.</summary>
    AuthFailed,

    /// <summary>iCloud asked to slow down; the sync pauses for a while.</summary>
    Throttled,

    /// <summary>The last sync failed for another reason (network, protocol); it is tried again.</summary>
    Failing,
}
