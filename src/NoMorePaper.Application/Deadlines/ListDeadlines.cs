using NoMorePaper.Application.Accounts;

namespace NoMorePaper.Application.Deadlines;

/// <summary>The deadlines page: open deadlines of every document the signed-in account sees, optionally with the done ones.</summary>
public sealed class ListDeadlines(IDeadlineStore deadlines, ICurrentAccount current)
{
    public Task<IReadOnlyList<DeadlineView>> ListAsync(bool includeDone, CancellationToken cancellationToken) =>
        deadlines.ListVisibleAsync(current.Id, from: null, to: null, includeDone, cancellationToken);
}
