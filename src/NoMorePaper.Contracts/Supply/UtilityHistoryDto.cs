namespace NoMorePaper.Contracts.Supply;

/// <summary>
/// The history of a utility contract (<c>GET /api/history/contracts/{id}?range=&amp;view=</c>): its periods in order, the
/// text summary of the selected figure and the local comparison.
/// </summary>
/// <param name="Provider">The contract's provider, for the path and the title.</param>
/// <param name="ConsumptionUnit">The meter's unit, of every consumption.</param>
/// <param name="PriceUnit">The unit every price is given per: kWh for energy, m³ for water.</param>
/// <param name="Currency">ISO 4217 code of all prices.</param>
/// <param name="Step">What one point covers.</param>
/// <param name="Summary">The summary of the selected figure; <c>null</c> with fewer than two points that have it.</param>
public sealed record UtilityHistoryDto(
    Guid ContractId,
    string Provider,
    CommodityDto Commodity,
    UnitDto ConsumptionUnit,
    UnitDto PriceUnit,
    string Currency,
    HistoryRangeDto Range,
    HistoryViewDto View,
    HistoryStepDto Step,
    IReadOnlyList<HistoryPointDto> Points,
    HistorySummaryDto? Summary,
    HistoryComparisonDto Comparison);
