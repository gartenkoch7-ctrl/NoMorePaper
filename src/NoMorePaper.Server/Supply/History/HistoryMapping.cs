using NoMorePaper.Application.Supply.History;
using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Server.Supply.History;

/// <summary>From the history use case to its DTOs. Pure logic; the DTO enums have the names and order of the Application ones.</summary>
internal static class HistoryMapping
{
    public static UtilityHistoryDto ToDto(this ContractHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        return new UtilityHistoryDto(
            history.ContractId,
            history.Provider,
            (CommodityDto)history.Commodity,
            (UnitDto)history.ConsumptionUnit,
            (UnitDto)history.PriceUnit,
            history.Currency,
            (HistoryRangeDto)history.Range,
            (HistoryViewDto)history.View,
            (HistoryStepDto)history.Step,
            [.. history.Points.Select(ToDto)],
            history.Summary is { } summary
                ? new HistorySummaryDto(summary.FirstFrom, summary.FirstValue, summary.LastFrom, summary.LastValue, summary.Change.ToDto(), summary.Total, summary.Count)
                : null,
            history.Comparison.ToDto());
    }

    private static HistoryPointDto ToDto(HistoryPoint point)
    {
        var figures = point.Figures;
        return new HistoryPointDto(
            figures.Period.From,
            figures.Period.To,
            figures.Consumption,
            figures.WorkingPrice,
            figures.BasePricePerMonth,
            figures.EffectivePrice,
            figures.Cost is { } cost ? new MoneyDto(cost.Value, cost.Currency) : null,
            point.Change?.ToDto(),
            figures.NeedsReview,
            figures.Partial);
    }

    private static HistoryComparisonDto ToDto(this HistoryComparison comparison) => new(
        comparison.TargetPrice,
        comparison.ComparedPrice,
        comparison.ComparedIsEffective,
        comparison.AgainstTarget?.ToDto(),
        comparison.Current?.ToDto(),
        comparison.Previous?.ToDto(),
        comparison.SincePrevious?.ToDto(),
        comparison.First?.ToDto(),
        comparison.SinceFirst?.ToDto(),
        comparison.TargetNotComparable);

    private static HistoryChangeDto ToDto(this HistoryChange change) => new(change.Fraction, (HistoryDirectionDto)change.Direction);

    private static TariffPriceDto ToDto(this TariffPrice price) => new(price.ValidFrom, price.WorkingPrice);
}
