namespace NoMorePaper.Contracts.Supply;

/// <summary>A tariff's gross working price per the history's price unit, from its first day.</summary>
public sealed record TariffPriceDto(DateOnly ValidFrom, decimal WorkingPrice);
