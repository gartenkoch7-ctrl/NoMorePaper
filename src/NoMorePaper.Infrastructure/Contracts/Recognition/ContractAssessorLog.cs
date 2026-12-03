using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Contracts.Recognition;

namespace NoMorePaper.Infrastructure.Contracts.Recognition;

/// <summary>
/// Log events of the contract request to the local LLM (Infrastructure 3470–3489, docs/kb/telemetrie.md); failures of
/// the request itself use the events of <c>OllamaLog</c>. Never names, numbers, prices or meter values.
/// </summary>
internal static partial class ContractAssessorLog
{
    [LoggerMessage(EventId = 3470, Level = LogLevel.Information, Message = "Model read {ExcerptLength} characters for a contract ({PromptEvalCount} prompt tokens) after {ElapsedMs} ms: kind {Kind}, {ReadingCount} meter values, prices: {HasPrices}")]
    public static partial void ContractAssessed(this ILogger logger, int excerptLength, int promptEvalCount, long elapsedMs, ContractDocumentKind kind, int readingCount, bool hasPrices);
}
