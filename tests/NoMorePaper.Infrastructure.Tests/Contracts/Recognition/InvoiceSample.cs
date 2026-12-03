using NoMorePaper.Application.Contracts.Recognition;

namespace NoMorePaper.Infrastructure.Tests.Contracts.Recognition;

/// <summary>One invented utility document: its text, what recognition knows of it, and the right answer of the model.</summary>
/// <param name="Hints">Whether the pre-filter lets it through to the model.</param>
/// <param name="Numbers">Every customer, contract or account number printed; any of them is a right contract number.</param>
/// <param name="Expected">The right answer, as parsed from <c>expected.json</c>.</param>
internal sealed record InvoiceSample(
    string Name,
    string Text,
    string? Correspondent,
    DateOnly DocumentDate,
    bool Hints,
    IReadOnlyList<string> Numbers,
    ContractReading Expected);
