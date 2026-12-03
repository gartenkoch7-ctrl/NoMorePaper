using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Processing;

namespace NoMorePaper.Infrastructure.Processing;

// Queuing an edit and dropping a job (M4b). Each statement joins the caller's open transaction, which
// has locked the document row first: the order recognition and deleting use too.
public sealed partial class JobQueue
{
    /// <inheritdoc />
    public async Task<bool> EnqueueEditAsync(Guid documentId, bool recognizeAfter, CancellationToken cancellationToken)
    {
        var edit = nameof(JobStage.Edit);
        var recognition = nameof(JobStage.Recognition);
        var separation = nameof(JobStage.Separation);
        var deadlines = nameof(JobStage.Deadlines);
        var contracts = nameof(JobStage.Contracts);
        var now = time.GetUtcNow();

        // A waiting recognition (or separation, which recognition follows) is taken over: its result would
        // describe the old pages anyway, and recognition follows the edit instead; the edit skips separation,
        // the user arranged the pages. One a Worker holds is left alone (the edit is refused); an expired claim
        // counts as free, its Worker loses it. The deadline stage is taken over even while a Worker runs it: its
        // result would describe the old pages, the deadlines of the new ones follow the edit (EndEditAsync), and
        // the Worker only loses its claim. The contract stage (M6), which follows the deadlines, likewise.
        var tookOverRecognition = await TakeOverAsync(documentId, recognition, separation, evenIfHeld: false, now, cancellationToken)
            .ConfigureAwait(false);
        var tookOver = tookOverRecognition
            || await TakeOverAsync(documentId, deadlines, contracts, evenIfHeld: true, now, cancellationToken).ConfigureAwait(false);
        if (tookOverRecognition)
        {
            _logger.RecognitionTakenOver(documentId);
        }
        else if (tookOver)
        {
            _logger.DeadlinesTakenOver(documentId);
        }
        else
        {
            var queued = await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO processing_jobs (document_id, stage, priority, attempt, next_attempt_at)
                VALUES ({documentId}, {edit}, 0, 0, {now})
                ON CONFLICT (document_id) DO NOTHING
                """,
                cancellationToken).ConfigureAwait(false);
            if (queued == 0)
            {
                _logger.EditRefusedJobPending(documentId);
                return false;
            }
        }

        var recognize = recognizeAfter || tookOverRecognition;
        await db.Database.ExecuteSqlAsync(
            $"UPDATE document_edits SET recognize_after = {recognize} WHERE document_id = {documentId}",
            cancellationToken).ConfigureAwait(false);
        return true;
    }

    // Turns a job at one of the two stages into the edit, a held one only when asked; whether there was one.
    private async Task<bool> TakeOverAsync(
        Guid documentId, string stage, string otherStage, bool evenIfHeld, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var edit = nameof(JobStage.Edit);
        return await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE processing_jobs SET stage = {edit}, priority = 0, attempt = 0, next_attempt_at = {now},
                claim_id = NULL, locked_until = NULL, last_error = NULL
            WHERE document_id = {documentId} AND stage IN ({stage}, {otherStage})
              AND ({evenIfHeld} OR locked_until IS NULL OR locked_until < {now})
            """,
            cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> CancelAsync(Guid documentId, CancellationToken cancellationToken) =>
        await db.ProcessingJobs.Where(job => job.DocumentId == documentId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;
}
