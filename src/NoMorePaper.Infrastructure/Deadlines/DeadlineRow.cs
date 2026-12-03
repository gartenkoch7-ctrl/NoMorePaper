using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Infrastructure.Deadlines;

/// <summary>What <see cref="EfDeadlineStore"/> reads per deadline in one query: the deadline and its document's columns the lists show.</summary>
internal sealed class DeadlineRow
{
    public required Deadline Deadline { get; init; }

    public required string DocumentTitle { get; init; }

    public string? Correspondent { get; init; }

    public bool CanEdit { get; init; }

    public bool InCalendar { get; init; }
}
