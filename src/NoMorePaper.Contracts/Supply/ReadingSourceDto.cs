using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Supply;

/// <summary>Where a meter value comes from; for the same day Manual › Invoice › Photo › HomeAssistant. Serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ReadingSourceDto>))]
public enum ReadingSourceDto
{
    /// <summary>Entered by hand.</summary>
    Manual,

    /// <summary>Read from a bill; "to be checked" until confirmed.</summary>
    Invoice,

    /// <summary>Read from a meter photo and confirmed before saving.</summary>
    Photo,

    /// <summary>The day's last value from Home Assistant.</summary>
    HomeAssistant,
}
