using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Deadlines;

/// <summary>What a deadline asks for (ADR-0028, F1); serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DeadlineKindDto>))]
public enum DeadlineKindDto
{
    /// <summary>Pay an amount.</summary>
    Payment,

    /// <summary>Last day to cancel a contract.</summary>
    Cancellation,

    /// <summary>An appointment; the only kind with a time of day.</summary>
    Appointment,

    /// <summary>Something runs out, e.g. an identity card.</summary>
    Expiry,

    /// <summary>Last day to object to a notice.</summary>
    Objection,

    /// <summary>Hand something in.</summary>
    Submission,

    /// <summary>Any other deadline.</summary>
    Other,
}
