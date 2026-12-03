namespace NoMorePaper.Domain.Supply.Analysis;

/// <summary>A price that applies from a day on, e.g. a tariff's working or effective price per unit.</summary>
/// <param name="From">First day the price applies.</param>
/// <param name="Price">The price, e.g. in EUR per kWh.</param>
public sealed record PricePoint(DateOnly From, decimal Price);
