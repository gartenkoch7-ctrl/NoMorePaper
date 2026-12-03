using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Supply;

/// <summary>Where a figure went, said in words next to its symbol; serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HistoryDirectionDto>))]
public enum HistoryDirectionDto
{
    /// <summary>Higher by at least 0.05 % (it shows as at least +0.1 %).</summary>
    Rose,

    /// <summary>Unchanged when rounded to 0.1 %.</summary>
    Same,

    /// <summary>Lower by at least 0.05 %.</summary>
    Fell,
}
