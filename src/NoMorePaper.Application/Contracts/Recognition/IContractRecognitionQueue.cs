using System.Diagnostics.CodeAnalysis;
using NoMorePaper.Application.Processing;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>
/// The <see cref="JobStage.Contracts"/> stage in the processing queue (M6): what the stage reads besides the document,
/// and its end. Apart from <see cref="IJobQueue"/>, like <c>IDeadlineQueue</c>.
/// </summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "A queue in the domain sense, like IJobQueue.")]
public interface IContractRecognitionQueue
{
    /// <summary>The claimed job's document's correspondent, owner, privacy, contract and the contracts it may be matched to.</summary>
    /// <returns>
    /// <c>null</c> when the claim is lost; for a document without owner a context with an empty owner and no candidates.
    /// </returns>
    Task<ContractContext?> ReadContractContextAsync(JobClaim claim, CancellationToken cancellationToken);

    /// <summary>
    /// Ends the contract stage in one transaction (ADR-0029): removes the tariffs and readings read from the document
    /// that nobody checked yet, and the shown price alert made from it with its special cancellation unless the plan uses
    /// it again; writes <paramref name="plan"/> (a suggested contract, the suggested link, tariff, readings, price alert
    /// and special cancellation deadline, each unless an equal one is there: a confirmed tariff, a stronger reading or
    /// a bill's reading stays, an alert of the contract for the same document or day is not made twice, a deadline of
    /// kind "Kündigung" on that day is used rather than made again); and removes the job. A link or value written by
    /// someone else after the check throws on its unique key; the attempt then fails like any other.
    /// </summary>
    Task<ContractsCommit> CompleteContractsAsync(JobClaim claim, ContractPlan plan, CancellationToken cancellationToken);
}
