using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Integration.V1;

/// <summary>
/// Kind of a deadline in the integration API v1; serialized as its name. Its own type, so the app's kinds can
/// change without breaking v1: members are only ever added (ADR-0028, F12).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DeadlineKindV1Dto>))]
public enum DeadlineKindV1Dto
{
    Payment,
    Cancellation,
    Appointment,
    Expiry,
    Objection,
    Submission,
    Other,
}
