using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Supply.History;

/// <summary>The history of one contract as the page shows it (<see cref="GetContractHistory"/>).</summary>
/// <param name="ConsumptionUnit">The meter's unit; the price unit while the contract has no meter.</param>
/// <param name="PriceUnit">What every price is given per (<see cref="CommodityUnits.PriceUnit"/>).</param>
/// <param name="Points">Periods with a price or a consumption, oldest first.</param>
/// <param name="Summary">Of the selected figure; <c>null</c> with fewer than two points that have it.</param>
public sealed record ContractHistory(
    Guid ContractId,
    string Provider,
    Commodity Commodity,
    Unit ConsumptionUnit,
    Unit PriceUnit,
    string Currency,
    HistoryRange Range,
    HistoryView View,
    HistoryStep Step,
    IReadOnlyList<HistoryPoint> Points,
    HistorySummary? Summary,
    HistoryComparison Comparison);
