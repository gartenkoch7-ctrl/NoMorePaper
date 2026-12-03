namespace NoMorePaper.Contracts.Supply;

/// <summary>A working price per unit or a base price per period.</summary>
/// <param name="Amount">At least 0, at most six decimal places, in the tariff's currency.</param>
public sealed record PriceComponentDto(decimal Amount, PriceBasisDto Basis);
