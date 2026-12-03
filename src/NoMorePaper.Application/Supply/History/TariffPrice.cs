namespace NoMorePaper.Application.Supply.History;

/// <summary>A tariff's gross working price per the price unit, from its first day (<see cref="HistorySource.PricesByTariff"/>).</summary>
/// <param name="ValidTo">Its last day; <c>null</c> while open-ended.</param>
public sealed record TariffPrice(DateOnly ValidFrom, decimal WorkingPrice, DateOnly? ValidTo = null);
