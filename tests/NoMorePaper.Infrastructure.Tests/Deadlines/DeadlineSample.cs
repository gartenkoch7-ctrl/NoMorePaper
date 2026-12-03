using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Infrastructure.Tests.Deadlines;

/// <summary>One sample document: its text, what recognition knows of it, and the deadlines it sets.</summary>
/// <param name="Hints">Whether the pre-filter lets it through to the model.</param>
/// <param name="Deadlines">Kind and day of each deadline, with the right answer of the model as JSON.</param>
internal sealed record DeadlineSample(
    string Name,
    string Text,
    string? Correspondent,
    DateOnly DocumentDate,
    bool Hints,
    IReadOnlyList<(DeadlineKind Kind, DateOnly Due, string Answer)> Deadlines);
