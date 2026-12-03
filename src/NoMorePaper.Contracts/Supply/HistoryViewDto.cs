using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Supply;

/// <summary>Which figure the chart, the summary and the column "change" show; serialized as its name, also in the query string.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HistoryViewDto>))]
public enum HistoryViewDto
{
    /// <summary>Gross working price per price unit.</summary>
    WorkingPrice,

    /// <summary>Gross price per price unit including the base price.</summary>
    EffectivePrice,

    /// <summary>Consumption in the meter's unit.</summary>
    Consumption,
}
