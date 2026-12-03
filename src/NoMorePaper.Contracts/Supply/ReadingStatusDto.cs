using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Supply;

/// <summary>How a stored meter value is shown: always a symbol and a word. Serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ReadingStatusDto>))]
public enum ReadingStatusDto
{
    /// <summary>Entered or confirmed by a person, and nothing contradicts it.</summary>
    Checked,

    /// <summary>"Please check": read from a bill, or another source differed much that day.</summary>
    ToCheck,

    /// <summary>"Contradiction": the meter's other values cannot all be true.</summary>
    Contradiction,
}
