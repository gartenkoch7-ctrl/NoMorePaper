using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>
/// An announced price increase (M6, ADR-0029), found by <see cref="PriceIncreaseDetector"/>: old and new prices, gross,
/// in euro, both base prices per <see cref="BaseBasis"/>. Stored as a row of <c>contract_price_alerts</c>.
/// </summary>
/// <param name="EffectiveFrom">First day of the new prices.</param>
/// <param name="OldWorkingPrice">Working price per unit before; <c>null</c> when unknown.</param>
/// <param name="NewWorkingPrice">Working price per unit from <paramref name="EffectiveFrom"/>; <c>null</c> when the letter does not say.</param>
/// <param name="OldBasePrice">Base price before; <c>null</c> when unknown.</param>
/// <param name="NewBasePrice">Base price from <paramref name="EffectiveFrom"/>; <c>null</c> when the letter does not say.</param>
/// <param name="BaseBasis">Period of both base prices; <c>null</c> without base prices.</param>
/// <param name="CancelBy">The last day of the special cancellation: as the letter says, else the day before the new prices.</param>
public sealed record PriceIncrease(
    DateOnly EffectiveFrom,
    decimal? OldWorkingPrice,
    decimal? NewWorkingPrice,
    decimal? OldBasePrice,
    decimal? NewBasePrice,
    PriceBasis? BaseBasis,
    DateOnly CancelBy);
