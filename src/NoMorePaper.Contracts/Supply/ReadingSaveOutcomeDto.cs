using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Supply;

/// <summary>How storing a meter value ended. Serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ReadingSaveOutcomeDto>))]
public enum ReadingSaveOutcomeDto
{
    /// <summary>Stored as the first value of its day.</summary>
    Added,

    /// <summary>Replaced the value of the same day.</summary>
    Replaced,

    /// <summary>A stronger source has the day; its value stays.</summary>
    Kept,

    /// <summary>The value looks odd; nothing was stored until the person confirms it (send it again with <c>ConfirmedUnusual</c>).</summary>
    NeedsConfirmation,
}
