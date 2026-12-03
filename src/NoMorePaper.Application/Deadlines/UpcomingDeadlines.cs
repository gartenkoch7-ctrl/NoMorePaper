namespace NoMorePaper.Application.Deadlines;

/// <summary>What the start page shows: the next open deadlines and how many are overdue.</summary>
/// <param name="Overdue">How many open deadlines the account sees are overdue.</param>
/// <param name="Next">Open deadlines due from today within the asked days, earliest first, at most the asked number.</param>
public sealed record UpcomingDeadlines(int Overdue, IReadOnlyList<DeadlineView> Next);
