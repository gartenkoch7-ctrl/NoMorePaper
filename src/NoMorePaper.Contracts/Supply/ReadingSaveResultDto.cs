namespace NoMorePaper.Contracts.Supply;

/// <summary>The answer to <c>POST /api/readings/contracts/{id}</c>.</summary>
/// <param name="Reading">The value of that day as it is stored now; <c>null</c> when nothing is stored.</param>
/// <param name="Warning">What looks odd; set with <see cref="ReadingSaveOutcomeDto.NeedsConfirmation"/>.</param>
/// <param name="ReferenceDay">The day of the value the warning compares with.</param>
/// <param name="ReferenceValue">That value.</param>
/// <param name="Conflict">Two sources differ much for that day; the stored value is "to be checked".</param>
public sealed record ReadingSaveResultDto(
    ReadingSaveOutcomeDto Outcome,
    ReadingDto? Reading,
    ReadingWarningDto Warning = ReadingWarningDto.None,
    DateOnly? ReferenceDay = null,
    decimal? ReferenceValue = null,
    bool Conflict = false);
