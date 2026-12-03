using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Supply;

/// <summary>How far the proposal from a meter photo is. Serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<MeterPhotoStatusDto>))]
public enum MeterPhotoStatusDto
{
    /// <summary>The OCR has not finished with the photo yet; ask again shortly.</summary>
    Pending,

    /// <summary>A candidate value was found; the person has to check it.</summary>
    Found,

    /// <summary>The OCR found no number that could be the meter value.</summary>
    NotFound,
}
