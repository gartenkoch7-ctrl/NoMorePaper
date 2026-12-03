using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Supply;

/// <summary>What looks odd about a value. Serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ReadingWarningDto>))]
public enum ReadingWarningDto
{
    None,

    /// <summary>Lower than the value of an earlier day.</summary>
    LowerThanEarlier,

    /// <summary>Higher than the value of a later day.</summary>
    HigherThanLater,

    /// <summary>Far more consumed since the last value than the days before suggest.</summary>
    UnusuallyLarge,
}
