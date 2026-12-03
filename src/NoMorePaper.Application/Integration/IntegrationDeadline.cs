using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Integration;

/// <summary>
/// A deadline for Home Assistant (ADR-0028, F14): only what a calendar event shows, never a document title,
/// amount or description.
/// </summary>
/// <param name="Title">"kind: correspondent" (<see cref="DeadlineTitle"/>).</param>
/// <param name="Link">The document in the app; <c>null</c> when the app's address is not set.</param>
/// <param name="RemindOn">The day to remind on (<see cref="DeadlineEligibility.RemindOn"/>).</param>
/// <param name="Confirmed">Confirmed, changed or added by hand.</param>
/// <param name="Overdue">Open and its day has gone by.</param>
public sealed record IntegrationDeadline(
    Guid Id,
    DeadlineKind Kind,
    DateOnly DueDate,
    TimeOnly? DueTime,
    string Title,
    Uri? Link,
    DateOnly RemindOn,
    bool Confirmed,
    bool Overdue);
