namespace NoMorePaper.Application.Deadlines;

/// <summary>
/// Queues the deadline stage for documents from before M5 (ADR-0028, F7: the last 12 months), after every other
/// job. Runs once per Worker start; documents looked at or queued already are not queued again. One whose stage
/// was given up (e.g. while the LLM service was down) was not looked at, so the next start tries it again.
/// </summary>
public sealed class EnqueueDeadlineBacklog(IDeadlineQueue queue, TimeProvider time)
{
    /// <summary>Priority of backlog jobs: after new uploads (0), the recognition backlog (10) and the page backlog (20).</summary>
    public const int Priority = 30;

    /// <summary>How far back documents are looked at, by the day they arrived.</summary>
    public const int Months = 12;

    /// <returns>How many documents were queued.</returns>
    public Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        return queue.EnqueueDeadlineBacklogAsync(Priority, now.AddMonths(-Months), now, cancellationToken);
    }
}
