using System.Globalization;
using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Supply.History;

namespace NoMorePaper.Web.Client.Tests.Supply.History;

/// <summary>A small electricity history: three months, the middle one without consumption, the last to be checked.</summary>
internal static class HistorySample
{
    public static readonly HistoryComparisonDto NoComparison = new(null, null, false, null, null, null, null, null, null);

    public static UtilityHistoryDto Electricity(HistoryViewDto view = HistoryViewDto.WorkingPrice, HistoryComparisonDto? comparison = null) => new(
        Guid.CreateVersion7(),
        "Stadtwerke Beispiel",
        CommodityDto.Electricity,
        UnitDto.KilowattHour,
        UnitDto.KilowattHour,
        "EUR",
        HistoryRangeDto.TwelveMonths,
        view,
        HistoryStepDto.Month,
        [
            Point(new DateOnly(2025, 1, 1), 250m, 0.278m, null, false),
            Point(new DateOnly(2025, 2, 1), null, 0.30m, new HistoryChangeDto(0.0791m, HistoryDirectionDto.Rose), false),
            Point(new DateOnly(2025, 3, 1), 2500m, 0.312m, new HistoryChangeDto(0.04m, HistoryDirectionDto.Rose), true),
        ],
        null,
        comparison ?? NoComparison);

    public static (HistoryFormat Format, HistoryTexts Texts) Tools(UtilityHistoryDto history, string culture = "de-DE")
    {
        var format = new HistoryFormat(history, CultureInfo.GetCultureInfo(culture));
        return (format, new HistoryTexts(new ResxLocalizer(culture), format, history));
    }

    private static HistoryPointDto Point(DateOnly from, decimal? consumption, decimal working, HistoryChangeDto? change, bool review) => new(
        from,
        from.AddMonths(1).AddDays(-1),
        consumption,
        working,
        12.9m,
        consumption is { } amount ? decimal.Round(((amount * working) + 12.9m) / amount, 6) : null,
        consumption is { } used ? new MoneyDto(decimal.Round((used * working) + 12.9m, 2), "EUR") : null,
        change,
        review);
}
