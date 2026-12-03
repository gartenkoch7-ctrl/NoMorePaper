namespace NoMorePaper.Domain.Supply.Analysis;

/// <summary>What to do with a second value for the same meter and day (<see cref="ReadingConflict.Decide"/>).</summary>
/// <param name="Replace">The new value replaces the stored one (<see cref="Reading.Replace"/>); otherwise the stored one stays.</param>
/// <param name="Conflict">
/// Two different sources disagree by more than the tolerance; the reading that stays is marked "to be checked"
/// (<see cref="Reading.MarkForReview"/>).
/// </param>
public sealed record ReadingDecision(bool Replace, bool Conflict);
