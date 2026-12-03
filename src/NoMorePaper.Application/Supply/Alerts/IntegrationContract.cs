using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Supply.Alerts;

/// <summary>
/// What Home Assistant gets of an active contract (<c>GET /api/v1/contracts</c>, M6 track G): the current gross working
/// price per unit, the cost of this calendar year and the last day to cancel. Every figure may be unknown.
/// </summary>
/// <param name="Id">The contract.</param>
/// <param name="Commodity">The commodity.</param>
/// <param name="Provider">The provider's name, as the household typed or confirmed it.</param>
/// <param name="CurrentPrice">Gross working price per <paramref name="PriceUnit"/> in the major currency unit (0.312 is 31.2 ct), or <c>null</c>.</param>
/// <param name="PriceUnit">The unit of the price, <c>null</c> exactly when there is no price.</param>
/// <param name="PriceCurrency">The currency of the price, <c>null</c> exactly when there is no price.</param>
/// <param name="YearCost">The cost of the current calendar year so far known (computed from readings, otherwise estimated from the prepayment), or <c>null</c>.</param>
/// <param name="YearCostEstimated">Whether <paramref name="YearCost"/> is an estimate from the prepayment.</param>
/// <param name="CancellationDate">The last day to cancel, or <c>null</c> if it is not known.</param>
public sealed record IntegrationContract(
    Guid Id,
    Commodity Commodity,
    string Provider,
    decimal? CurrentPrice,
    Unit? PriceUnit,
    string? PriceCurrency,
    Money? YearCost,
    bool YearCostEstimated,
    DateOnly? CancellationDate);
