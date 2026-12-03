namespace NoMorePaper.Contracts.Supply;

/// <summary>
/// The local comparison (ADR-0029): only the contract's own tariffs and the user's own target price, never anything
/// from outside. Prices are gross per the history's price unit.
/// </summary>
/// <param name="TargetPrice">The target price set on the contract, per the price unit; <c>null</c> when none is set or it cannot be converted.</param>
/// <param name="ComparedPrice">The price the target is compared with: the last effective price in the effective view, otherwise the current working price.</param>
/// <param name="ComparedIsEffective">Whether <paramref name="ComparedPrice"/> is an effective price.</param>
/// <param name="AgainstTarget">Change from the target to the compared price, e.g. +0.11 = 11 % above it; <c>null</c> without both.</param>
/// <param name="Current">The tariff valid today, else the newest; <c>null</c> without tariffs.</param>
/// <param name="Previous">The tariff before <paramref name="Current"/>; <c>null</c> without one.</param>
/// <param name="First">The first known tariff when it is neither <paramref name="Previous"/> nor <paramref name="Current"/>.</param>
/// <param name="TargetNotComparable">A target is set on the contract, but cannot be converted to the price unit (gas meter in m³ without factor); <paramref name="TargetPrice"/> is then <c>null</c>.</param>
public sealed record HistoryComparisonDto(
    decimal? TargetPrice,
    decimal? ComparedPrice,
    bool ComparedIsEffective,
    HistoryChangeDto? AgainstTarget,
    TariffPriceDto? Current,
    TariffPriceDto? Previous,
    HistoryChangeDto? SincePrevious,
    TariffPriceDto? First,
    HistoryChangeDto? SinceFirst,
    bool TargetNotComparable = false);
