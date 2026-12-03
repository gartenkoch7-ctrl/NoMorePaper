namespace NoMorePaper.Application.Supply.History;

/// <summary>
/// The local comparison (ADR-0029): the price now against the user's target price and against the contract's own
/// earlier tariffs. Uses nothing from outside. Pure logic.
/// </summary>
public static class LocalComparison
{
    /// <param name="tariffs">The contract's tariff prices, oldest first (<see cref="HistorySource.PricesByTariff"/>).</param>
    /// <param name="points">The history's points, oldest first; the effective view compares the last full period's effective price.</param>
    /// <param name="targetPrice">The target price, gross per the price unit (<see cref="HistorySource.TargetPerPriceUnit"/>); <c>null</c> when none is set.</param>
    /// <param name="today">The tariff valid on this day is the current one; without one, the newest that has begun.</param>
    public static HistoryComparison Of(
        IReadOnlyList<TariffPrice> tariffs, IReadOnlyList<PeriodFigures> points, HistoryView view, decimal? targetPrice, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(tariffs);
        ArgumentNullException.ThrowIfNull(points);
        var currentIndex = CurrentIndex(tariffs, today);
        var current = currentIndex < 0 ? null : tariffs[currentIndex];
        var previous = currentIndex > 0 ? tariffs[currentIndex - 1] : null;
        var first = currentIndex > 1 ? tariffs[0] : null;

        var comparesEffective = view == HistoryView.EffectivePrice;
        var compared = comparesEffective
            ? points.LastOrDefault(point => point.ValueOf(HistoryView.EffectivePrice) is not null)?.EffectivePrice
            : current?.WorkingPrice;
        var againstTarget = targetPrice is { } target && compared is { } price ? HistoryChange.Between(target, price) : null;

        return new HistoryComparison(
            targetPrice,
            compared,
            comparesEffective,
            againstTarget,
            current,
            previous,
            previous is null || current is null ? null : HistoryChange.Between(previous.WorkingPrice, current.WorkingPrice),
            first,
            first is null || current is null ? null : HistoryChange.Between(first.WorkingPrice, current.WorkingPrice));
    }

    // The tariff valid today (where two overlap, the one that began last, as HistorySource does); without one the
    // newest that has begun (an ended contract), and before any has begun the newest.
    private static int CurrentIndex(IReadOnlyList<TariffPrice> tariffs, DateOnly today)
    {
        var valid = -1;
        var begun = -1;
        for (var i = 0; i < tariffs.Count; i++)
        {
            if (tariffs[i].ValidFrom > today)
            {
                continue;
            }

            begun = i;
            if (tariffs[i].ValidTo is null || tariffs[i].ValidTo >= today)
            {
                valid = i;
            }
        }

        return valid >= 0 ? valid : begun >= 0 ? begun : tariffs.Count - 1;
    }
}
