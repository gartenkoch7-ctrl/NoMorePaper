using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Deadlines;

/// <summary>Whether deadlines of a kind go into the account's calendar and reminders; serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DeadlineAdoptionDto>))]
public enum DeadlineAdoptionDto
{
    /// <summary>As soon as it is recognized.</summary>
    Automatic,

    /// <summary>Once confirmed, changed or added by hand; the factory setting.</summary>
    AfterConfirmation,

    /// <summary>Never.</summary>
    Never,
}
