namespace NoMorePaper.Contracts.Integration.V1;

/// <summary>
/// A deadline for Home Assistant (<c>GET /api/v1/deadlines</c>, ADR-0028, F14): only what a calendar event
/// shows, never a document title, amount or content. Fields are only ever added.
/// </summary>
/// <param name="DueTime">Time of day, local time; only for appointments.</param>
/// <param name="Title">"kind: correspondent" as in the calendar, e.g. "Zahlung: Stadtwerke".</param>
/// <param name="Link">The document in the app; <c>null</c> when the app's address is not set.</param>
/// <param name="RemindOn">The day to remind on: due date minus the account's lead time for the kind.</param>
/// <param name="Confirmed">Confirmed, changed or added by hand; <c>false</c> while recognized automatically.</param>
/// <param name="Overdue">Its day has gone by and it is still open.</param>
public sealed record DeadlineV1Dto(
    Guid Id,
    DeadlineKindV1Dto Kind,
    DateOnly DueDate,
    TimeOnly? DueTime,
    string Title,
    Uri? Link,
    DateOnly RemindOn,
    bool Confirmed,
    bool Overdue);
