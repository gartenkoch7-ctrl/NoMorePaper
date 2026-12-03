namespace NoMorePaper.Application.Processing;

/// <summary>
/// Which step a processing job is at. One job per document goes through the stages in order, each
/// with retries of its own (<see cref="Domain.Processing.RetryPolicy"/>); a stage runner
/// (<see cref="IStageRunner"/>, keyed by stage) carries it out.
/// </summary>
public enum JobStage
{
    /// <summary>OCR and archive PDF; a failure for good marks the document as failed.</summary>
    Ocr,

    /// <summary>
    /// Fields by the local LLM, after OCR; after a failure for good the document stays done without fields
    /// and the job moves on to <see cref="Deadlines"/> when its text was not looked at for deadlines yet.
    /// </summary>
    Recognition,

    /// <summary>
    /// A planned edit of a done document (<see cref="Editing.DocumentEdit"/>): new edited version, OCR,
    /// new archive. Until it is complete the document keeps its previous version.
    /// </summary>
    Edit,

    /// <summary>Looks for documents in a multi-page scan (stack separation) with the local LLM, after OCR.</summary>
    Separation,

    /// <summary>
    /// Looks for deadlines with the local LLM, after recognition (M5, ADR-0028); also when the fields are
    /// confirmed. After it, and after a failure for good, the job moves on to <see cref="Contracts"/> for a text that
    /// names a utility, else it is removed; the document stays done.
    /// </summary>
    Deadlines,

    /// <summary>
    /// Assigns a bill or price letter to a utility contract with the local LLM, after <see cref="Deadlines"/> (M6,
    /// ADR-0029): suggests a contract, reads prices and meter values "to be checked". Never gives up the document; a
    /// failure for good only removes the job. Only texts that name a commodity and a utility term come here.
    /// </summary>
    Contracts,
}
