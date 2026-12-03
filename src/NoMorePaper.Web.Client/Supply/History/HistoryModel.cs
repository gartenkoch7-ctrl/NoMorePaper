using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Web.Client.Supply.History;

/// <summary>
/// The table rows and the chart points of one history, made from the same points with the same formatter, so the
/// chart never shows a number the table does not (ADR-0029, plan M6 D). Pure logic.
/// </summary>
public sealed class HistoryModel
{
    /// <summary>The chart and the summary need two values of the figure; with fewer the page says so instead.</summary>
    public const int MinChartPoints = 2;

    public HistoryModel(UtilityHistoryDto history, HistoryFormat format, HistoryTexts texts)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(texts);
        var rows = new List<HistoryRow>(history.Points.Count);
        var points = new List<ChartPoint>();
        foreach (var point in history.Points)
        {
            rows.Add(new HistoryRow(
                point.From,
                texts.RowPeriod(point),
                point.WorkingPrice is { } working ? format.Price(working) : null,
                point.BasePricePerMonth is { } basePrice ? format.Money(basePrice) : null,
                point.EffectivePrice is { } effective ? format.Price(effective) : null,
                point.Consumption is { } consumption ? format.Consumption(consumption) : null,
                point.Cost is { } cost ? format.Money(cost.Value) : null,
                texts.Change(point),
                HistoryFormat.ValueOf(history.View, point) is null ? null : point.Change?.Direction,
                point.NeedsReview));
            if (HistoryFormat.ValueOf(history.View, point) is { } value)
            {
                points.Add(new ChartPoint(rows.Count - 1, SlotOf(history.Step, point.From), format.AxisLabel(point.From), format.Figure(history.View, value), value, texts.PointName(point, value)));
            }
        }

        Rows = rows;
        Points = points;
    }

    public IReadOnlyList<HistoryRow> Rows { get; }

    /// <summary>The points that have the selected figure, oldest first.</summary>
    public IReadOnlyList<ChartPoint> Points { get; }

    /// <summary>Whether there are enough values for the chart and the summary.</summary>
    public bool HasChart => Points.Count >= MinChartPoints;

    private static int SlotOf(HistoryStepDto step, DateOnly from) => step == HistoryStepDto.Year ? from.Year : (from.Year * 12) + from.Month - 1;

    /// <summary>The table cell of a row that shows the selected figure, e.g. the working price.</summary>
    public static string? CellOf(HistoryRow row, HistoryViewDto view)
    {
        ArgumentNullException.ThrowIfNull(row);
        return view switch
        {
            HistoryViewDto.WorkingPrice => row.WorkingPrice,
            HistoryViewDto.EffectivePrice => row.EffectivePrice,
            _ => row.Consumption,
        };
    }
}
