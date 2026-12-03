using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Supply;

/// <summary>How far back the history of a contract reaches; serialized as its name, also in the query string.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HistoryRangeDto>))]
public enum HistoryRangeDto
{
    /// <summary>The last 12 calendar months, this month included.</summary>
    TwelveMonths,

    /// <summary>The last 36 calendar months, this month included.</summary>
    ThreeYears,

    /// <summary>Everything from the first known price or meter value; per year when that is more than 36 months.</summary>
    All,
}
