using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Calendar;

/// <summary>An open deadline of a document the account sees (not in the trash); the sync applies <see cref="DeadlineEligibility"/>.</summary>
/// <param name="Correspondent">Name of the document's correspondent for the title; <c>null</c> when it has none.</param>
public sealed record CalendarCandidate(Deadline Deadline, string? Correspondent);
