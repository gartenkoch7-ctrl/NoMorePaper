namespace NoMorePaper.Contracts.Supply;

/// <summary>The history of a utility contract: periods in order, plus what the text summary says.</summary>
/// <param name="Unit">Unit of consumption and prices per unit.</param>
/// <param name="Currency">ISO 4217 code of all prices.</param>
/// <param name="PriceChangeSinceFirst">Change of the effective price since the first period, e.g. 0.12 for +12 %; <c>null</c> with fewer than two prices.</param>
/// <param name="TargetPrice">The user's target price per unit (local comparison); <c>null</c> when none is set.</param>
public sealed record UtilityHistoryDto(
    Guid ContractId,
    UnitDto Unit,
    string Currency,
    IReadOnlyList<HistoryPointDto> Points,
    decimal? PriceChangeSinceFirst,
    decimal? TargetPrice);
