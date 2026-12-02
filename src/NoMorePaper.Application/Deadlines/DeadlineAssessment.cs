namespace NoMorePaper.Application.Deadlines;

/// <summary>The local LLM's answer about the deadlines of a document (<see cref="IDeadlineAssessor"/>), before the checks.</summary>
/// <param name="Candidates">The deadlines it read, at most <see cref="DeadlineChecks.MaxDeadlines"/>; empty when it found none.</param>
public sealed record DeadlineAssessment(IReadOnlyList<DeadlineCandidate> Candidates);
