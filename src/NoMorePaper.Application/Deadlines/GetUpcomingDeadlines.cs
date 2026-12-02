using NoMorePaper.Application.Accounts;

namespace NoMorePaper.Application.Deadlines;

/// <summary>"Next deadlines" of the start page: up to five open ones within 14 days, and how many are overdue.</summary>
public sealed class GetUpcomingDeadlines(IDeadlineStore deadlines, ICurrentAccount current, TimeProvider time)
{
    public const int Days = 14;
    public const int Max = 5;

    public Task<UpcomingDeadlines> GetAsync(CancellationToken cancellationToken) =>
        deadlines.UpcomingAsync(current.Id, DeadlineClock.Today(time.GetUtcNow()), Days, Max, cancellationToken);
}
