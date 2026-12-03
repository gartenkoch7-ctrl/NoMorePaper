using System.Diagnostics;
using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Processing;
using NoMorePaper.Application.Recognition;
using NoMorePaper.Application.Telemetry;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Processing;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>
/// The <see cref="JobStage.Contracts"/> stage of a claimed job, after the deadlines (M6, ADR-0029): a text without
/// commodity and utility term never reaches the LLM (<see cref="ContractHints"/>); otherwise the local LLM reads the
/// head and the text around the terms, <see cref="ContractChecks"/> keeps what the text backs,
/// <see cref="ContractMatcher"/> finds the contract or suggests a new one, and the queue writes the plan
/// (<see cref="ContractPlanner"/>): prices and meter values "to be checked", a price increase with its deadline.
/// </summary>
/// <remarks>
/// Contracts are an extra: a failed attempt is retried like recognition, and after the last one the job is removed and
/// the document stays done. A busy LLM hands the job back without counting the attempt. Exceptions while the Worker
/// stops are passed on, so the caller hands the job back.
/// </remarks>
internal sealed class ContractsStageRunner(
    IContractAssessor assessor,
    IContractRecognitionQueue contracts,
    TimeProvider time,
    ILogger<ContractsStageRunner> logger) : IStageRunner
{
    public async Task RunAsync(IJobQueue queue, JobClaim claim, CancellationToken stoppingToken)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(claim);
        using var activity = ApplicationTelemetry.Source.StartActivity("nomorepaper.contracts.document");
        activity?.SetTag("nomorepaper.contracts.attempt", claim.Attempt);
        var started = time.GetTimestamp();
        var id = claim.DocumentId;
        logger.ContractsStageStarted(id, claim.Attempt);

        if (claim.Attempt > RetryPolicy.MaxAttempts)
        {
            // Only possible when the Worker was killed during every attempt (crash, out of memory).
            activity?.SetStatus(ActivityStatusCode.Error);
            await RecordFailureAsync(queue, claim, "The contract stage was interrupted in every attempt", started, stoppingToken).ConfigureAwait(false);
            return;
        }

        try
        {
            if (await queue.ReadAsync(claim, stoppingToken).ConfigureAwait(false) is not { } document
                || await contracts.ReadContractContextAsync(claim, stoppingToken).ConfigureAwait(false) is not { } context)
            {
                logger.ContractsClaimLost(claim.Attempt, id);
                return;
            }

            var found = await FindAsync(document, context, stoppingToken).ConfigureAwait(false);
            switch (await contracts.CompleteContractsAsync(claim, found.Plan, stoppingToken).ConfigureAwait(false))
            {
                case ContractsCommit.ClaimLost:
                    logger.ContractsClaimLost(claim.Attempt, id);
                    break;
                case ContractsCommit.Changed:
                    logger.ContractsDocumentChanged(id);
                    break;
                default:
                    // Only a recorded result counts: one discarded with a lost claim is looked at again.
                    Report(id, found, started);
                    break;
            }
        }
        catch (LlmBusyException) when (!stoppingToken.IsCancellationRequested)
        {
            // Nothing was asked, so the attempt does not count; the job is due again at once.
            var released = await queue.ReleaseAsync(claim, stoppingToken).ConfigureAwait(false);
            logger.ContractsLlmBusy(id, released);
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

    private async Task<Finding> FindAsync(Document document, ContractContext context, CancellationToken stoppingToken)
    {
        // The queue moves only documents with text, owner and hints here (JobQueue.EndOrLookForContractsAsync); they may have
        // changed since, and the plan then removes what earlier runs read from the old text.
        if (document is not { OwnerId: not null, ContentText: { } text } || string.IsNullOrWhiteSpace(text))
        {
            return new Finding(ContractPlan.Nothing(context), "skipped", document.OwnerId is null ? "no-owner" : "no-text", null, []);
        }

        if (!ContractHints.HasHints(text))
        {
            return new Finding(ContractPlan.Nothing(context), "no-hints", "no-hints", null, []);
        }

        var documentDate = document.DocumentDate ?? DateOnly.FromDateTime(document.ReceivedAt.UtcDateTime);
        var reading = await assessor.AssessAsync(ContractHints.Excerpts(text), context.Correspondent, documentDate, stoppingToken)
            .ConfigureAwait(false);
        var (checkedReading, rejected) = ContractChecks.Apply(reading, text);
        var match = ContractMatcher.Match(checkedReading, context);
        var now = time.GetUtcNow();
        var plan = ContractPlanner.Plan(checkedReading, context, match, document.Id, DateOnly.FromDateTime(now.UtcDateTime), now);
        var outcome = plan.ContractId is null ? "none" : match.IsNew ? "suggested" : "matched";
        var reason = plan.ContractId is null ? (checkedReading.IsUtilityDocument ? match.By : "no-utility-document") : match.By;
        return new Finding(plan, outcome, reason, match, rejected);
    }

    private void Report(Guid id, Finding found, long started)
    {
        foreach (var field in found.Rejected)
        {
            logger.ContractValueRejected(field, id);
            ContractsStageLog.RejectedValues.Add(1, new KeyValuePair<string, object?>(ContractsStageLog.FieldTag, field));
        }

        var elapsed = time.GetElapsedTime(started);
        var tag = new KeyValuePair<string, object?>(ContractsStageLog.OutcomeTag, found.Outcome);
        ContractsStageLog.Completed.Add(1, tag);
        ContractsStageLog.Duration.Record(elapsed.TotalSeconds, tag);
        var plan = found.Plan;
        if (plan.ContractId is not { } contractId)
        {
            logger.ContractsStageSkipped(id, found.Reason);
            return;
        }

        logger.ContractsStageMatched(
            id, contractId, found.Reason, found.Match?.IsNew ?? false, plan.Tariff is null ? 0 : 1, plan.MeterValues.Count, plan.Increase is not null,
            (long)elapsed.TotalMilliseconds, found.Rejected.Count);
        if (plan.Increase is not null)
        {
            ContractsStageLog.PriceIncreases.Add(1);
            logger.PriceIncreaseFound(id, contractId, plan.SpecialCancellation is not null);
        }
    }

    // Never permanent: the model or its service may work again later. After the last attempt the queue removes
    // only the job (JobQueue.Failure.cs); the document stays done.
    private async Task RecordFailureAsync(IJobQueue queue, JobClaim claim, string reason, long started, CancellationToken stoppingToken)
    {
        var id = claim.DocumentId;
        try
        {
            var recorded = await queue.FailAsync(claim, reason, permanent: false, time.GetUtcNow(), stoppingToken).ConfigureAwait(false);
            switch (recorded.Outcome)
            {
                case FailureOutcome.ClaimLost:
                    logger.ContractsClaimLost(claim.Attempt, id);
                    break;
                case FailureOutcome.GivenUp:
                    var tag = new KeyValuePair<string, object?>(ContractsStageLog.OutcomeTag, "given_up");
                    ContractsStageLog.Completed.Add(1, tag);
                    ContractsStageLog.Duration.Record(time.GetElapsedTime(started).TotalSeconds, tag);
                    logger.ContractsGivenUp(id, claim.Attempt, reason);
                    break;
                default:
                    ContractsStageLog.Duration.Record(
                        time.GetElapsedTime(started).TotalSeconds, new KeyValuePair<string, object?>(ContractsStageLog.OutcomeTag, "retry"));
                    logger.ContractsAttemptFailed(claim.Attempt, id, reason, recorded.NextAttemptAt ?? time.GetUtcNow());
                    break;
            }
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            logger.ContractsNotRecorded(id, exception.GetType().Name);
        }
    }

    private sealed record Finding(ContractPlan Plan, string Outcome, string Reason, ContractMatch? Match, IReadOnlyList<string> Rejected);
}
