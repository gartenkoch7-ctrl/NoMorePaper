using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Deadlines;

/// <summary>Where a deadline stands; serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DeadlineStateDto>))]
public enum DeadlineStateDto
{
    /// <summary>Still to be done.</summary>
    Open,

    /// <summary>Checked off; can be reopened.</summary>
    Done,

    /// <summary>Thrown away as wrongly recognized.</summary>
    Dismissed,
}
