using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Deadlines;

/// <summary>The values an editor sets when adding or changing a deadline.</summary>
public sealed record DeadlineEdit(DeadlineKind Kind, DateOnly DueDate, TimeOnly? DueTime, string? What);
