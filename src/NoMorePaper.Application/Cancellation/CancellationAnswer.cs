using NoMorePaper.Application.Classification;

namespace NoMorePaper.Application.Cancellation;

/// <summary>The answer to the preview or the making of a letter.</summary>
/// <param name="Outcome">
/// <see cref="ChangeOutcome.Changed"/> when the letter was composed (and made); <see cref="ChangeOutcome.Invalid"/> with a
/// <paramref name="Letter"/> when mandatory values are missing, without one when a value is too long.
/// </param>
/// <param name="Letter">The composed letter, also when incomplete, so the dialog can name what is missing.</param>
/// <param name="DocumentId">The document the PDF became, once made.</param>
public sealed record CancellationAnswer(ChangeOutcome Outcome, CancellationLetter? Letter, Guid? DocumentId)
{
    public override string ToString() => nameof(CancellationAnswer);
}
