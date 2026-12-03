using System.Diagnostics.CodeAnalysis;
using NoMorePaper.Application.Processing;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Deadlines;

/// <summary>
/// The <see cref="JobStage.Deadlines"/> stage in the processing queue (M5): what the stage reads besides the
/// document, its end, and the backlog. Apart from <see cref="IJobQueue"/>, like <c>ISeparationQueue</c>.
/// </summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "A queue in the domain sense, like IJobQueue.")]
public interface IDeadlineQueue
{
    /// <summary>The name of the claimed job's document's correspondent, for the prompt.</summary>
    /// <returns><c>null</c> when the document has none, or the claim is lost.</returns>
    Task<string?> ReadCorrespondentAsync(JobClaim claim, CancellationToken cancellationToken);

    /// <summary>
    /// Ends the deadline stage in one transaction (ADR-0028): removes the document's open deadlines that were
    /// recognized and nobody confirmed yet, unless <paramref name="found"/> holds the same one again (it keeps its
    /// row) or it is due further back than <see cref="DeadlineChecks.MaxDaysPast"/> days (the checks could not
    /// find it again); adds <paramref name="found"/> unless a deadline of the same kind and day is left
    /// (confirmed, added by hand, done or dismissed: a dismissed one keeps it from coming back), notes when the
    /// document was looked at, and moves the job on to <see cref="JobStage.Contracts"/> for a text that names a utility
    /// (M6), else removes it.
    /// </summary>
    /// <param name="found">The checked deadlines (<see cref="DeadlineChecks"/>); empty when there are none.</param>
    /// <returns><c>false</c> when the claim is lost and nothing was changed.</returns>
    Task<bool> CompleteDeadlinesAsync(JobClaim claim, IReadOnlyList<Deadline> found, CancellationToken cancellationToken);

    /// <summary>
    /// Queues the deadline stage for every done, recognized document with text and owner that arrived since
    /// <paramref name="since"/>, was never looked at for deadlines and has no job (ADR-0028, F7). Documents not
    /// recognized yet are left to the recognition backlog, documents without page information to the page backlog
    /// (M4b); the deadline stage follows both.
    /// </summary>
    /// <param name="priority">Priority of the new jobs; a higher number runs after every other job.</param>
    /// <param name="now">When the new jobs are due.</param>
    /// <returns>How many jobs were queued.</returns>
    Task<int> EnqueueDeadlineBacklogAsync(int priority, DateTimeOffset since, DateTimeOffset now, CancellationToken cancellationToken);
}
