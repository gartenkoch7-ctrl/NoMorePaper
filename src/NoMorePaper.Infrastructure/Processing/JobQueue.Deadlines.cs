using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Application.Processing;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Infrastructure.Contracts;
using NoMorePaper.Infrastructure.Persistence;

namespace NoMorePaper.Infrastructure.Processing;

// The deadline stage (M5, ADR-0028): after recognition, also for confirmed fields; recognition sends jobs here
// in JobQueue.Recognition.cs.
public sealed partial class JobQueue : IDeadlineQueue
{
    /// <inheritdoc />
    public async Task<string?> ReadCorrespondentAsync(JobClaim claim, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        return await db.Documents.AsNoTracking()
            .Where(document => document.Id == claim.DocumentId
                && db.ProcessingJobs.Any(job => job.DocumentId == claim.DocumentId && job.ClaimId == claim.ClaimId))
            .Join(db.Correspondents, document => document.CorrespondentId, correspondent => correspondent.Id, (_, correspondent) => correspondent.Name)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> CompleteDeadlinesAsync(JobClaim claim, IReadOnlyList<Deadline> found, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(found);
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // The document first, then the job (see LockDocumentAsync); changing a deadline locks the document
            // too, so a confirmation committed before is seen below and never replaced.
            await LockDocumentAsync(claim.DocumentId, cancellationToken).ConfigureAwait(false);
            var job = await LockClaimedJobAsync(claim, cancellationToken).ConfigureAwait(false);
            if (job is null)
            {
                return false;
            }

            var now = time.GetUtcNow();
            await ReplaceAutomaticDeadlinesAsync(claim.DocumentId, found, now, cancellationToken).ConfigureAwait(false);
            var document = await FindDocumentAsync(claim.DocumentId, cancellationToken).ConfigureAwait(false);
            document.MarkDeadlinesScanned(now);
            await EndOrLookForContractsAsync(job, document, cancellationToken).ConfigureAwait(false);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
    }

    /// <inheritdoc />
    public Task<int> EnqueueDeadlineBacklogAsync(int priority, DateTimeOffset since, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // One statement; a job that appears meanwhile (a new upload, another Worker's backlog) is kept. A document
        // without page information is left to the page backlog, which runs at the same start: its analysis moves
        // on to the deadlines (EndOrLookForDeadlinesAsync), so neither backlog takes the document from the other.
        var stage = nameof(JobStage.Deadlines);
        var done = nameof(ProcessingState.Done);
        var none = nameof(RecognitionState.None);
        var dueAt = now.ToUniversalTime();
        var from = since.ToUniversalTime();
        // {0} stage, {1} priority, {2} due, {3} Done, {4} not recognized, {5} arrived since.
        return db.Database.ExecuteSqlAsync(
            FormattableStringFactory.Create(
                $$"""
                INSERT INTO processing_jobs (document_id, stage, priority, attempt, next_attempt_at)
                SELECT d.id, {0}, {1}, 0, {2} FROM documents d
                WHERE d.state = {3} AND d.recognition <> {4} AND d.owner_id IS NOT NULL AND d.content_text ~ '\S'
                  AND d.deadline_scan_at IS NULL AND d.received_at >= {5} AND {{TrashSql.NotInTrash}}
                  AND EXISTS (SELECT 1 FROM document_pages p WHERE p.document_id = d.id)
                  AND NOT EXISTS (SELECT 1 FROM processing_jobs j WHERE j.document_id = d.id)
                ON CONFLICT (document_id) DO NOTHING
                """,
                stage,
                priority,
                dueAt,
                done,
                none,
                from),
            cancellationToken);
    }

    // Only what this answer could have found again is replaced: a deadline found again unchanged keeps its row
    // (its id is the calendar event's UID), and one too far in the past for the checks stays as it was. A finding
    // is new only if no kept deadline matches it, also by the kind and day it had before an editor changed them
    // (Deadline.Matches). The caller holds the document's lock and saves.
    private async Task ReplaceAutomaticDeadlinesAsync(Guid documentId, IReadOnlyList<Deadline> found, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var existing = await db.Deadlines.Where(deadline => deadline.DocumentId == documentId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var oldest = DateOnly.FromDateTime(now.UtcDateTime).AddDays(-DeadlineChecks.MaxDaysPast);
        var own = found.Where(deadline => deadline.DocumentId == documentId).ToList();
        var ofAlerts = await KeepAlertCancellationsAsync(documentId, existing, own, cancellationToken).ConfigureAwait(false);
        var replaced = existing
            .Where(deadline => deadline.IsAutomatic && deadline.State == DeadlineState.Open && deadline.DueDate >= oldest
                && !ofAlerts.Contains(deadline.Id)
                && !own.Exists(other => IsSame(other, deadline)))
            .ToList();
        db.Deadlines.RemoveRange(replaced);
        var kept = existing.Except(replaced).ToList();
        foreach (var deadline in own)
        {
            if (!kept.Exists(other => other.Matches(deadline.Kind, deadline.DueDate)))
            {
                db.Deadlines.Add(deadline);
                kept.Add(deadline);
            }
        }
    }

    // The special cancellation of a price alert belongs to the contract stage (M6): it keeps or removes it with the
    // alert, so a given-up contract run never leaves the alert without its deadline. A dismissed alert's deadline is
    // left alone as well, else every run would replace it and its calendar entry (new UID each time). One this answer found again
    // (same kind and day) is taken over: unhooked from the alert, it stays a deadline of this stage whatever the
    // contract stage plans; a contract run that still needs it hooks it on again (KeepCancellationAsync). Returns
    // the deadlines left to the contract stage.
    private async Task<List<Guid>> KeepAlertCancellationsAsync(
        Guid documentId, List<Deadline> existing, List<Deadline> own, CancellationToken cancellationToken)
    {
        var ofAlerts = await db.Set<ContractPriceAlertRow>()
            .Where(alert => alert.DocumentId == documentId && alert.DeadlineId != null)
            .Select(alert => alert.DeadlineId!.Value).ToListAsync(cancellationToken).ConfigureAwait(false);
        var takenOver = existing
            .Where(deadline => ofAlerts.Contains(deadline.Id) && own.Exists(other => deadline.Matches(other.Kind, other.DueDate)))
            .Select(deadline => deadline.Id)
            .ToList();
        if (takenOver.Count > 0)
        {
            await db.Set<ContractPriceAlertRow>()
                .Where(alert => alert.DeadlineId != null && takenOver.Contains(alert.DeadlineId.Value))
                .ExecuteUpdateAsync(setters => setters.SetProperty(alert => alert.DeadlineId, (Guid?)null), cancellationToken)
                .ConfigureAwait(false);
        }

        return [.. ofAlerts.Except(takenOver)];
    }

    private static bool IsSame(Deadline one, Deadline other) =>
        one.Kind == other.Kind && one.DueDate == other.DueDate && one.DueTime == other.DueTime && one.What == other.What && one.Amount == other.Amount;

    // After recognition the deadlines follow whenever there is text and an owner, also for confirmed fields
    // (MoveOnAsync in JobQueue.cs stops at confirmed ones, which recognition must not change). The scan mark goes
    // in the caller's transaction: the text is not looked at yet, so a stage given up or dropped with the
    // document's move to the trash leaves the document to the backlog of the next start (ADR-0028). A document
    // without text (e.g. after an edit left only a photo) has nothing to look at: the automatic deadlines of the
    // text that is gone go at once, as the stage would remove them, without a job waiting for the model; so do the
    // unchecked contract values read from it (M6).
    private async Task MoveOnToDeadlinesAsync(ProcessingJob job, Document document, CancellationToken cancellationToken)
    {
        if (document.IsInTrash)
        {
            db.ProcessingJobs.Remove(job);
            return;
        }

        if (document.OwnerId is null || string.IsNullOrWhiteSpace(document.ContentText))
        {
            // A text without owner (M1, before setup) is not looked at yet: it and its deadlines wait for the
            // recognition backlog.
            if (string.IsNullOrWhiteSpace(document.ContentText))
            {
                var now = time.GetUtcNow();
                await ReplaceAutomaticDeadlinesAsync(document.Id, [], now, cancellationToken).ConfigureAwait(false);
                await Findings.ForgetAsync(document.Id, cancellationToken).ConfigureAwait(false);
                await db.Database.ExecuteSqlAsync(
                    $"UPDATE documents SET deadline_scan_at = {now} WHERE id = {document.Id}", cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await ForgetDeadlineScanAsync(document.Id, cancellationToken).ConfigureAwait(false);
            }

            db.ProcessingJobs.Remove(job);
            return;
        }

        await ForgetDeadlineScanAsync(document.Id, cancellationToken).ConfigureAwait(false);
        job.Stage = JobStage.Deadlines;
        job.Attempt = 0;
        job.NextAttemptAt = time.GetUtcNow();
        job.ClaimId = null;
        job.LockedUntil = null;
        job.LastError = null;
    }

    // A job that ends without looking at the text (a page analysis, a given-up recognition) moves on to the deadlines
    // only when that text was not looked at yet, with text and owner; else it goes. A page analysis goes on only for a
    // document the deadline backlog would take (ADR-0028, F7: recognized, from the last months): the deadline backlog
    // leaves documents without pages to it. A given-up recognition goes on whatever the age, as a successful one
    // does: its text may be new (an edit, OCR again), and an old text is looked at only once.
    private async Task EndOrLookForDeadlinesAsync(ProcessingJob job, Document document, bool likeBacklog, CancellationToken cancellationToken)
    {
        var since = time.GetUtcNow().AddMonths(-EnqueueDeadlineBacklog.Months);
        if (document is { DeadlineScanAt: null, IsInTrash: false, OwnerId: not null } && !string.IsNullOrWhiteSpace(document.ContentText)
            && (!likeBacklog || (document.ReceivedAt >= since && document.Recognition != RecognitionState.None)))
        {
            await MoveOnToDeadlinesAsync(job, document, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            db.ProcessingJobs.Remove(job);
        }
    }

    // The text (or what the stage reads with it) changed, or is about to: its deadlines are not looked at yet.
    // SQL, as the caller's copy of the document may be untracked; only changed columns are saved later.
    private async Task ForgetDeadlineScanAsync(Guid documentId, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlAsync(
            $"UPDATE documents SET deadline_scan_at = NULL WHERE id = {documentId}", cancellationToken).ConfigureAwait(false);
}
