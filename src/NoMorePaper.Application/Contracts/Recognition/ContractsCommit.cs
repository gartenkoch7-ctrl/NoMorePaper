namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>How <see cref="IContractRecognitionQueue.CompleteContractsAsync"/> ended.</summary>
public enum ContractsCommit
{
    /// <summary>The plan is written and the job removed.</summary>
    Done,

    /// <summary>The claim was lost; nothing was changed.</summary>
    ClaimLost,

    /// <summary>
    /// Owner, privacy or contract of the document changed since the context was read, or the planned contract is gone
    /// or no longer one the document's values may go to: nothing was taken and the job
    /// was handed back without counting the attempt, so the next one plans with what holds now.
    /// </summary>
    Changed,
}
