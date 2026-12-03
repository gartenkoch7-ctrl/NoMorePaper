using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Supply.History;

/// <summary>The figures of one period of the history (<see cref="HistorySource.Figures"/>); prices gross per the price unit.</summary>
/// <param name="Consumption">In the meter's unit; <c>null</c> unless meter values cover every day of the period.</param>
/// <param name="WorkingPrice">Of the tariff valid last in the period; <c>null</c> without one.</param>
/// <param name="BasePricePerMonth">Of the same tariff, per month; <c>null</c> without one.</param>
/// <param name="EffectivePrice">Total of the period divided by its consumption; <c>null</c> without both.</param>
/// <param name="Cost">Total of the period in its currency, rounded to cents; <c>null</c> without consumption and a tariff for every day.</param>
/// <param name="NeedsReview">A tariff or meter value behind the figures is still "to be checked".</param>
/// <param name="Partial">A month or year cut short at today or at the contract's last day: its consumption and effective price are not comparable.</param>
public sealed record PeriodFigures(
    BillingPeriod Period,
    decimal? Consumption,
    decimal? WorkingPrice,
    decimal? BasePricePerMonth,
    decimal? EffectivePrice,
    Money? Cost,
    bool NeedsReview,
    bool Partial = false)
{
    /// <summary>
    /// The figure of <paramref name="view"/> as chart, change and summary use it. A partial period has no consumption or
    /// effective price there: a few days against full months would read as a steep fall (the table still shows them).
    /// </summary>
    public decimal? ValueOf(HistoryView view) => view switch
    {
        HistoryView.WorkingPrice => WorkingPrice,
        HistoryView.EffectivePrice => Partial ? null : EffectivePrice,
        HistoryView.Consumption => Partial ? null : Consumption,
        _ => throw new ArgumentOutOfRangeException(nameof(view), view, "Unknown view."),
    };
}
