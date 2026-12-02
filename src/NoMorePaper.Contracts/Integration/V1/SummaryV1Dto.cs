namespace NoMorePaper.Contracts.Integration.V1;

/// <summary>
/// Numbers for Home Assistant (<c>GET /api/v1/summary</c>, ADR-0028, F14), as the token's account sees them
/// (without private documents unless the token includes them). Fields are only ever added.
/// </summary>
/// <param name="ToReview">Documents whose fields wait for review.</param>
/// <param name="NewDocuments7Days">Documents received in the last seven days.</param>
/// <param name="OpenDeadlines">Open deadlines that are not past, overdue ones included.</param>
/// <param name="OverdueDeadlines">Open deadlines whose day has gone by.</param>
public sealed record SummaryV1Dto(int ToReview, int NewDocuments7Days, int OpenDeadlines, int OverdueDeadlines);
