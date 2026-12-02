using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;

namespace NoMorePaper.Application.Deadlines;

/// <summary>
/// One deadline as the local LLM read it off a document (<see cref="IDeadlineAssessor"/>), not checked yet: the
/// model only copies what is written, <see cref="DeadlineChecks"/> checks it against the text and
/// <see cref="DeadlineDate"/> does the arithmetic (ADR-0028, F6). Any value may be missing.
/// </summary>
/// <param name="Kind">What it asks for; <c>null</c> when the model named no kind of the fixed list.</param>
/// <param name="Date">A date with year as written.</param>
/// <param name="Day">Day of a date the text gives without year; needs <paramref name="Month"/>.</param>
/// <param name="Month">Month of a date the text gives without year (1–12); needs <paramref name="Day"/>.</param>
/// <param name="Relative">A span from the document date ("binnen 14 Tagen").</param>
/// <param name="Time">Time of day, meant for appointments only.</param>
/// <param name="What">What is to be done, a short German phrase.</param>
/// <param name="Amount">The amount to pay.</param>
public sealed record DeadlineCandidate(
    DeadlineKind? Kind,
    DateOnly? Date,
    int? Day,
    int? Month,
    RelativeSpan? Relative,
    TimeOnly? Time,
    string? What,
    Money? Amount);
