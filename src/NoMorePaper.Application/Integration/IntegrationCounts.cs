namespace NoMorePaper.Application.Integration;

/// <summary>Numbers for Home Assistant (ADR-0028, F14), as a token sees them.</summary>
/// <param name="ToReview">Documents whose fields wait for the account's review.</param>
/// <param name="NewDocuments">Documents received within <see cref="GetIntegrationSummary.NewDocumentsSpan"/>.</param>
/// <param name="OpenDeadlines">Open deadlines that are not past (<see cref="Domain.Deadlines.Deadline.IsPast"/>), overdue ones included.</param>
/// <param name="OverdueDeadlines">Open deadlines whose day has gone by (<see cref="Domain.Deadlines.Deadline.IsOverdue"/>).</param>
public sealed record IntegrationCounts(int ToReview, int NewDocuments, int OpenDeadlines, int OverdueDeadlines);
