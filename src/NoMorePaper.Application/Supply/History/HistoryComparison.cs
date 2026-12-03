namespace NoMorePaper.Application.Supply.History;

/// <summary>
/// The local comparison (ADR-0029, <see cref="LocalComparison"/>): the contract's own target price and its own earlier
/// tariffs, nothing from outside.
/// </summary>
/// <param name="TargetPrice">The contract's target price per the price unit (<see cref="HistorySource.TargetPerPriceUnit"/>).</param>
/// <param name="ComparedPrice">The last full period's effective price in the effective view, otherwise the current working price.</param>
/// <param name="AgainstTarget">From the target to the compared price: +0.11 means 11 % above the target.</param>
/// <param name="First">The first tariff when it is neither <paramref name="Previous"/> nor <paramref name="Current"/>.</param>
/// <param name="TargetNotComparable">A target is set, but per a meter unit that cannot be converted (gas in m³ without factor).</param>
public sealed record HistoryComparison(
    decimal? TargetPrice,
    decimal? ComparedPrice,
    bool ComparedIsEffective,
    HistoryChange? AgainstTarget,
    TariffPrice? Current,
    TariffPrice? Previous,
    HistoryChange? SincePrevious,
    TariffPrice? First,
    HistoryChange? SinceFirst,
    bool TargetNotComparable = false);
