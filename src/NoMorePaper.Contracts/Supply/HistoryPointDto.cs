using NoMorePaper.Contracts.Classification;

namespace NoMorePaper.Contracts.Supply;

/// <summary>
/// One period of a contract's history: consumption and prices. The chart, the table and the text summary show the
/// same points (ADR-0029: never information only in the chart).
/// </summary>
/// <param name="Consumption">Consumed in the period, in the history's unit; <c>null</c> without two meter values.</param>
/// <param name="WorkingPrice">Gross working price per unit; <c>null</c> without a tariff.</param>
/// <param name="BasePricePerMonth">Gross base price per month; <c>null</c> without a tariff.</param>
/// <param name="EffectivePrice">Gross price per unit including the base price; <c>null</c> without consumption or tariff.</param>
/// <param name="Cost">Gross cost of the period; <c>null</c> without consumption or tariff.</param>
/// <param name="PriceRise">Rise of the effective price over the period before, e.g. 0.12; <c>null</c> when it did not rise.</param>
/// <param name="NeedsReview">A value of the period is still "to be checked".</param>
public sealed record HistoryPointDto(
    DateOnly From,
    DateOnly To,
    decimal? Consumption,
    decimal? WorkingPrice,
    decimal? BasePricePerMonth,
    decimal? EffectivePrice,
    MoneyDto? Cost,
    decimal? PriceRise,
    bool NeedsReview);
