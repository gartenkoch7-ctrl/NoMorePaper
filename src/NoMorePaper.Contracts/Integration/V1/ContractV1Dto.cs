namespace NoMorePaper.Contracts.Integration.V1;

/// <summary>
/// An active contract for Home Assistant (<c>GET /api/v1/contracts</c>, token scope "read", M6 track G ADR-0007): the
/// current price, this year's cost and the last day to cancel. Every figure may be <c>null</c>; fields are only ever added.
/// </summary>
/// <param name="Id">The contract.</param>
/// <param name="Commodity">What it supplies.</param>
/// <param name="Provider">The provider's name.</param>
/// <param name="CurrentPrice">Gross working price per unit in the major currency unit (0.312 is 31.2 ct), or <c>null</c>.</param>
/// <param name="PriceUnit"><c>kWh</c>, <c>MWh</c> or <c>m3</c>; <c>null</c> exactly when there is no price.</param>
/// <param name="PriceCurrency">ISO currency code of the price; <c>null</c> exactly when there is no price.</param>
/// <param name="YearCost">The cost of the current calendar year, or <c>null</c> if unknown.</param>
/// <param name="YearCostCurrency">ISO currency code of <paramref name="YearCost"/>.</param>
/// <param name="YearCostEstimated">Whether <paramref name="YearCost"/> is estimated from the prepayment.</param>
/// <param name="CancellationDate">The last day to cancel, or <c>null</c> if it is not known.</param>
public sealed record ContractV1Dto(
    Guid Id,
    CommodityV1Dto Commodity,
    string Provider,
    decimal? CurrentPrice,
    string? PriceUnit,
    string? PriceCurrency,
    decimal? YearCost,
    string? YearCostCurrency,
    bool YearCostEstimated,
    DateOnly? CancellationDate);
