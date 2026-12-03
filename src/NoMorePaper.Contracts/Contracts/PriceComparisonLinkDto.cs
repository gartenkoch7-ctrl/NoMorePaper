using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Contracts.Contracts;

/// <summary>
/// The CHECK24 address the confirmation dialog shows word for word before the browser opens it (ADR-0029). It holds at
/// most commodity, yearly consumption and postcode; NoMorePaper itself sends nothing. Water has no comparison.
/// </summary>
/// <param name="Address">The exact address that opens in the browser after confirmation.</param>
/// <param name="YearlyConsumption">In kWh; <c>null</c> when it is not in the address.</param>
/// <param name="PostalCode">Postcode of the supply point; <c>null</c> when it is not in the address.</param>
public sealed record PriceComparisonLinkDto(Uri Address, CommodityDto Commodity, decimal? YearlyConsumption, string? PostalCode);
