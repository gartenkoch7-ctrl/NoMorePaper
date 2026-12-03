using NoMorePaper.Contracts.Classification;

namespace NoMorePaper.Contracts.Supply;

/// <summary>
/// One period of a contract's history (a month or a year). The chart, the table and the text summary show the same
/// points (ADR-0029: never information only in the chart). Prices are gross, per the history's price unit.
/// </summary>
/// <param name="To">Last day, included; today or the contract's last day for the current period.</param>
/// <param name="Consumption">Consumed in the period, in the meter's unit; <c>null</c> unless meter values cover every day.</param>
/// <param name="WorkingPrice">Working price of the tariff valid last in the period; <c>null</c> without one.</param>
/// <param name="BasePricePerMonth">Base price of that tariff per month; <c>null</c> without one.</param>
/// <param name="EffectivePrice">Total of the period divided by its consumption; <c>null</c> without both.</param>
/// <param name="Cost">Gross cost of the period in its currency, rounded to cents; <c>null</c> without consumption and tariffs for every day.</param>
/// <param name="Change">Change of the selected figure over the point before that has one; <c>null</c> for the first and without the figure.</param>
/// <param name="NeedsReview">A tariff or meter value behind the period is still "to be checked".</param>
/// <param name="Partial">
/// The running month or year, cut off at today (<paramref name="To"/>). Its consumption, cost and effective price cover
/// only those days: they are listed, but have no change, no chart point and are not in the summary.
/// </param>
public sealed record HistoryPointDto(
    DateOnly From,
    DateOnly To,
    decimal? Consumption,
    decimal? WorkingPrice,
    decimal? BasePricePerMonth,
    decimal? EffectivePrice,
    MoneyDto? Cost,
    HistoryChangeDto? Change,
    bool NeedsReview,
    bool Partial = false);
