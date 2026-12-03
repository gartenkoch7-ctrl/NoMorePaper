using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Supply;

/// <summary>What one point of the history covers; serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HistoryStepDto>))]
public enum HistoryStepDto
{
    /// <summary>A calendar month.</summary>
    Month,

    /// <summary>A calendar year ("All" over more than 36 months).</summary>
    Year,
}
