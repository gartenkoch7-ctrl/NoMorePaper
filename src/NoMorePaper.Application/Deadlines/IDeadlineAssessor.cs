using NoMorePaper.Application.Recognition;

namespace NoMorePaper.Application.Deadlines;

/// <summary>
/// Asks the local LLM which deadlines a document sets (M5, ADR-0028): a second request after recognition, with a
/// prompt of its own, that reads only the text around the signal words (<see cref="DeadlineHints.Excerpts"/>).
/// One request per document, with the priority of recognition, since the asking stage holds a job's lock.
/// </summary>
public interface IDeadlineAssessor
{
    /// <param name="excerpts">The text around the signal words; never the whole document.</param>
    /// <param name="correspondent">Name of the document's correspondent, if it has one.</param>
    /// <param name="documentDate">The document date, or the day it arrived; spans in the text count from it.</param>
    /// <exception cref="LlmBusyException">The LLM stayed busy too long; nothing was asked.</exception>
    /// <remarks>Any other exception means the LLM gave no usable answer (unreachable, out of time, unusable answer).</remarks>
    Task<DeadlineAssessment> AssessAsync(string excerpts, string? correspondent, DateOnly documentDate, CancellationToken cancellationToken);
}
