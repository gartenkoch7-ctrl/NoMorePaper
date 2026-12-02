namespace NoMorePaper.Contracts.Deadlines;

/// <summary>Changes a deadline (<c>PUT /api/deadlines/{id}</c>); it then counts as confirmed.</summary>
/// <param name="DueTime">Time of day; only for <see cref="DeadlineKindDto.Appointment"/>, otherwise <c>null</c>.</param>
/// <param name="What">What is to be done, at most 80 characters; <c>null</c> or blank for nothing.</param>
public sealed record DeadlineChangeDto(DeadlineKindDto Kind, DateOnly DueDate, TimeOnly? DueTime, string? What);
