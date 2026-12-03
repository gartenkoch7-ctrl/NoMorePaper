using NoMorePaper.Application.Recognition;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>
/// Asks the local LLM what a utility document says (M6, ADR-0029): a request after the deadline stage, with a prompt
/// of its own, that reads only the head of the text and the parts around its utility terms
/// (<see cref="ContractHints.Excerpts"/>). One request per document, with the priority of recognition.
/// </summary>
public interface IContractAssessor
{
    /// <param name="excerpts">The head and the text around the utility terms; never the whole document.</param>
    /// <param name="correspondent">Name of the document's correspondent, if it has one.</param>
    /// <param name="documentDate">The document date, or the day it arrived.</param>
    /// <exception cref="LlmBusyException">The LLM stayed busy too long; nothing was asked.</exception>
    /// <remarks>Any other exception means the LLM gave no usable answer (unreachable, out of time, unusable answer).</remarks>
    Task<ContractReading> AssessAsync(string excerpts, string? correspondent, DateOnly documentDate, CancellationToken cancellationToken);
}
