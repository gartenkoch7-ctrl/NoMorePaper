using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Cancellation;

/// <summary>A mandatory value of a cancellation letter; serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<LetterFieldDto>))]
public enum LetterFieldDto
{
    SenderName,
    SenderStreet,
    SenderPostalCode,
    SenderCity,
}
