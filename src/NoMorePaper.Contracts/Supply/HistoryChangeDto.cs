namespace NoMorePaper.Contracts.Supply;

/// <summary>A change from one figure to another.</summary>
/// <param name="Fraction">Relative change, e.g. 0.12 for +12 %; <c>null</c> when the figure before was 0.</param>
/// <param name="Direction">Where it went; agrees with <paramref name="Fraction"/> rounded to 0.1 %.</param>
public sealed record HistoryChangeDto(decimal? Fraction, HistoryDirectionDto Direction);
