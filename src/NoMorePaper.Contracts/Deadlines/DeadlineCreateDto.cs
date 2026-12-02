namespace NoMorePaper.Contracts.Deadlines;

/// <summary>Adds a deadline by hand to the document in the route (<c>POST /api/documents/{id}/deadlines</c>).</summary>
/// <param name="DueTime">Time of day; only for <see cref="DeadlineKindDto.Appointment"/>, otherwise <c>null</c>.</param>
/// <param name="What">What is to be done, at most 80 characters; <c>null</c> or blank for nothing.</param>
public sealed record DeadlineCreateDto(DeadlineKindDto Kind, DateOnly DueDate, TimeOnly? DueTime, string? What);
