using System.Diagnostics;
using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Processing;
using NoMorePaper.Application.Recognition;
using NoMorePaper.Application.Telemetry;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Processing;

namespace NoMorePaper.Application.Deadlines;

/// <summary>
/// The <see cref="JobStage.Deadlines"/> stage of a claimed job, after recognition (M5, ADR-0028): a text
/// without signal word and date never reaches the LLM (<see cref="DeadlineHints"/>); otherwise the local LLM
/// reads the text around the signal words, <see cref="DeadlineChecks"/> keeps what the text backs, and the
/// queue replaces the deadlines nobody confirmed yet.
/// </summary>
/// <remarks>
/// Deadlines are an extra: a failed attempt is retried like recognition, and after the last one the document stays
/// done and the job is removed or moves on to the contracts (<see cref="IJobQueue.FailAsync"/>). A busy LLM hands the job back without counting the attempt.
/// Exceptions while the Worker stops are passed on, so the caller hands the job back.
/// </remarks>
internal sealed class DeadlineStageRunner(
    IDeadlineAssessor assessor,
    IDeadlineQueue deadlines,
    TimeProvider time,
    ILogger<DeadlineStageRunner> logger) : IStageRunner
{
    public async Task RunAsync(IJobQueue queue, JobClaim claim, CancellationToken stoppingToken)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(claim);
        using var activity = ApplicationTelemetry.Source.StartActivity("nomorepaper.deadlines.document");
        activity?.SetTag("nomorepaper.deadlines.attempt", claim.Attempt);
        var started = time.GetTimestamp();
        var id = claim.DocumentId;
        logger.DeadlinesStarted(id, claim.Attempt);

        if (claim.Attempt > RetryPolicy.MaxAttempts)
        {
            // Only possible when the Worker was killed during every attempt (crash, out of memory).
            activity?.SetStatus(ActivityStatusCode.Error);
            await RecordFailureAsync(queue, claim, "The deadline stage was interrupted in every attempt", started, stoppingToken)
                .ConfigureAwait(false);
            return;
        }

        try
        {
            if (await queue.ReadAsync(claim, stoppingToken).ConfigureAwait(false) is not { } document)
            {
                logger.DeadlinesClaimLost(claim.Attempt, id);
                return;
            }

            var (found, outcome, rejected) = await FindAsync(claim, document, stoppingToken).ConfigureAwait(false);
            if (!await deadlines.CompleteDeadlinesAsync(claim, found, stoppingToken).ConfigureAwait(false))
            {
                logger.DeadlinesClaimLost(claim.Attempt, id);
                return;
            }

            // Only a recorded result counts: one discarded with a lost claim is looked at again.
            Report(id, found.Count, outcome, rejected, started);
        }
        catch (LlmBusyException) when (!stoppingToken.IsCancellationRequested)
        {
            // Nothing was asked, so the attempt does not count; the job is due again at once.
            var released = await queue.ReleaseAsync(claim, stoppingToken).ConfigureAwait(false);
            logger.DeadlinesLlmBusy(id, released);
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            await RecordFailureAsync(queue, claim, TechnicalReason(exception), started, stoppingToken).ConfigureAwait(false);
        }
    }

    // Like recognition: exception messages may quote the model's answer or name hosts, so only the type is kept;
    // the assessor's own exception carries a fixed reason (e.g. an HTTP status code).
    private static string TechnicalReason(Exception exception) => exception switch
    {
        RecognitionException recognition => $"{nameof(RecognitionException)}: {recognition.Message}",
        _ => exception.GetType().Name,
    };

    private async Task<(IReadOnlyList<Deadline> Found, string Outcome, IReadOnlyList<string> Rejected)> FindAsync(
        JobClaim claim, Document document, CancellationToken stoppingToken)
    {
        // The queue moves only documents with text and owner here (JobQueue.MoveOnToDeadlinesAsync); they may have
        // changed since, and the replace then removes the automatic deadlines.
        if (document is not { OwnerId: not null, ContentText: { } text } || string.IsNullOrWhiteSpace(text))
        {
            logger.DeadlinesSkipped(document.Id, document.OwnerId is null ? "no-owner" : "no-text");
            return ([], "skipped", []);
        }

        if (!DeadlineHints.HasHints(text))
        {
            logger.NoHints(document.Id);
            return ([], "no-hints", []);
        }

        var documentDate = document.DocumentDate ?? DateOnly.FromDateTime(document.ReceivedAt.UtcDateTime);
        var correspondent = await deadlines.ReadCorrespondentAsync(claim, stoppingToken).ConfigureAwait(false);
        var assessment = await assessor.AssessAsync(DeadlineHints.Excerpts(text), correspondent, documentDate, stoppingToken)
            .ConfigureAwait(false);

        var now = time.GetUtcNow();
        var (found, rejected) = DeadlineChecks.Apply(
            assessment.Candidates, text, document.Id, documentDate, DateOnly.FromDateTime(now.UtcDateTime), now);
        return (found, found.Count > 0 ? "found" : "none", rejected);
    }

    private void Report(Guid id, int count, string outcome, IReadOnlyList<string> rejected, long started)
    {
        foreach (var field in rejected)
        {
            logger.DeadlineValueRejected(field, id);
            DeadlineStageLog.RejectedValues.Add(1, new KeyValuePair<string, object?>(DeadlineStageLog.FieldTag, field));
        }

        var elapsed = time.GetElapsedTime(started);
        var tag = new KeyValuePair<string, object?>(DeadlineStageLog.OutcomeTag, outcome);
        DeadlineStageLog.Completed.Add(1, tag);
        DeadlineStageLog.Duration.Record(elapsed.TotalSeconds, tag);
        if (outcome is "found" or "none")
        {
            logger.DeadlinesFound(id, count, (long)elapsed.TotalMilliseconds, rejected.Count);
        }
    }

    // Never permanent: the model or its service may work again later. After the last attempt the queue removes
    // only the job (JobQueue.Failure.cs); the document stays done without new deadlines.
    private async Task RecordFailureAsync(IJobQueue queue, JobClaim claim, string reason, long started, CancellationToken stoppingToken)
    {
        var id = claim.DocumentId;
        try
        {
            var recorded = await queue.FailAsync(claim, reason, permanent: false, time.GetUtcNow(), stoppingToken).ConfigureAwait(false);
            switch (recorded.Outcome)
            {
                case FailureOutcome.ClaimLost:
                    logger.DeadlinesClaimLost(claim.Attempt, id);
                    break;
                case FailureOutcome.GivenUp:
                    var tag = new KeyValuePair<string, object?>(DeadlineStageLog.OutcomeTag, "given_up");
                    DeadlineStageLog.Completed.Add(1, tag);
                    DeadlineStageLog.Duration.Record(time.GetElapsedTime(started).TotalSeconds, tag);
                    logger.DeadlinesGivenUp(id, claim.Attempt, reason);
                    break;
                default:
                    DeadlineStageLog.Duration.Record(
                        time.GetElapsedTime(started).TotalSeconds, new KeyValuePair<string, object?>(DeadlineStageLog.OutcomeTag, "retry"));
                    logger.DeadlinesAttemptFailed(claim.Attempt, id, reason, recorded.NextAttemptAt ?? time.GetUtcNow());
                    break;
            }
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            logger.DeadlinesNotRecorded(id, exception.GetType().Name);
        }
    }
}
