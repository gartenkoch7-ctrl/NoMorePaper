using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Contracts.Check24;

/// <summary>
/// The CHECK24 address the confirmation dialog shows word for word before the browser opens it (ADR-0029). It holds at
/// most commodity, yearly consumption and postcode; NoMorePaper itself sends nothing. Water and district heating have
/// no comparison.
/// </summary>
/// <param name="Address">
/// The exact address that opens in the browser after confirmation: filled in for <see cref="PriceComparisonOutcomeDto.Prefilled"/>,
/// the empty comparison for <see cref="PriceComparisonOutcomeDto.Fallback"/>, otherwise <c>null</c>.
/// </param>
/// <param name="YearlyConsumption">
/// In whole kWh (gas converted from m³); <c>null</c> when not given or not valid. An invalid postcode keeps it.
/// </param>
/// <param name="PostalCode">Postcode as it goes into the address; <c>null</c> when not given or not valid.</param>
/// <param name="ConversionFactor">kWh per m³ the consumption was converted with; <c>null</c> when nothing was converted.</param>
/// <param name="IsApproximation">Converted with the approximation of 10 kWh per m³: the dialog asks to check the value.</param>
/// <param name="Problem">For <see cref="PriceComparisonOutcomeDto.Invalid"/>: the value that is not valid.</param>
public sealed record PriceComparisonLinkDto(
    PriceComparisonOutcomeDto Outcome,
    CommodityDto Commodity,
    Uri? Address,
    int? YearlyConsumption,
    string? PostalCode,
    decimal? ConversionFactor,
    bool IsApproximation,
    PriceComparisonProblemDto? Problem);
