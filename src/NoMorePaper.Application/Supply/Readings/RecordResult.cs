using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Readings;

namespace NoMorePaper.Application.Supply.Readings;

/// <summary>The result of <see cref="RecordReading"/>.</summary>
/// <param name="Reading">The value of that day as it is stored now; <c>null</c> when nothing is.</param>
/// <param name="Finding">What looked odd; set for <see cref="RecordOutcome.NeedsConfirmation"/>.</param>
/// <param name="Conflict">Two sources differ much for that day; the stored value is marked "to be checked".</param>
public sealed record RecordResult(RecordOutcome Outcome, Reading? Reading = null, PlausibilityFinding? Finding = null, bool Conflict = false);
