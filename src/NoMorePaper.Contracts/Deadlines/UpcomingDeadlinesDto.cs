namespace NoMorePaper.Contracts.Deadlines;

/// <summary>"Next deadlines" on the start page (<c>GET /api/deadlines/upcoming</c>).</summary>
/// <param name="Overdue">How many open deadlines the account sees are overdue.</param>
/// <param name="Next">Open deadlines due from today within the next 14 days, earliest first, at most five.</param>
public sealed record UpcomingDeadlinesDto(int Overdue, IReadOnlyList<DeadlineDto> Next);
