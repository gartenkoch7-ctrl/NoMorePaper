using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Contracts;

/// <summary>Unit of a notice period; serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<NoticeUnitDto>))]
public enum NoticeUnitDto
{
    Days,

    Weeks,

    Months,
}
