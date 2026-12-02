using NoMorePaper.Application.Classification;

namespace NoMorePaper.Application.Deadlines;

/// <summary>The result of <see cref="AddDeadline"/>.</summary>
/// <param name="Deadline">The new deadline when <paramref name="Outcome"/> is <see cref="ChangeOutcome.Changed"/>, else <c>null</c>.</param>
public sealed record AddedDeadline(ChangeOutcome Outcome, DeadlineView? Deadline);
