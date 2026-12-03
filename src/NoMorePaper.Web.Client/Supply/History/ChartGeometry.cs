using System.Globalization;
using System.Text;

namespace NoMorePaper.Web.Client.Supply.History;

/// <summary>
/// Where the history chart draws its points, line and grid, in SVG pixels. The chart is as wide as its points need
/// (at least <see cref="MinSpacing"/> each, so every value label fits) and scrolls sideways when the page is narrower;
/// the browser zoom scales it like text. Pure logic.
/// </summary>
public static class ChartGeometry
{
    /// <summary>Smallest distance between two points: room for a value label such as "31,24".</summary>
    public const double MinSpacing = 72;

    /// <summary>Plot width a short history is spread over.</summary>
    public const double MinPlotWidth = 720;

    public const double Left = 72;

    public const double Top = 56;

    public const double PlotHeight = 240;

    public const double Bottom = 72;

    public const double Right = 24;

    private const int TargetTicks = 4;

    /// <summary>The layout of <paramref name="values"/>, in order; empty without values.</summary>
    /// <param name="values">The figures, oldest first.</param>
    /// <param name="slots">
    /// The x position of each value (ascending), e.g. its month; a jump of more than 1 leaves a gap and breaks the line.
    /// Default: one after the other.
    /// </param>
    public static ChartLayout For(IReadOnlyList<decimal> values, IReadOnlyList<int>? slots = null)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (slots is not null && slots.Count != values.Count)
        {
            throw new ArgumentException("One slot per value.", nameof(slots));
        }

        var offsets = values.Select((_, index) => slots is null ? index : slots[index] - slots[0]).ToList();
        var slotCount = offsets.Count == 0 ? 0 : offsets[^1] + 1;
        var spacing = slotCount == 0 ? MinSpacing : Math.Max(MinSpacing, MinPlotWidth / slotCount);
        var plotRight = Left + (spacing * slotCount);
        var plotBottom = Top + PlotHeight;
        var ticks = Ticks(values);
        var low = ticks.Count == 0 ? 0m : ticks[0];
        var high = ticks.Count == 0 ? 1m : ticks[^1];
        double YOf(decimal value) => Round(plotBottom - ((double)((value - low) / (high - low)) * PlotHeight));

        var spots = values.Select((value, index) => new ChartSpot(Round(Left + (spacing * (offsets[index] + 0.5))), YOf(value))).ToList();
        return new ChartLayout(
            Round(plotRight + Right),
            Top + PlotHeight + Bottom,
            Left,
            Top,
            Round(plotRight),
            plotBottom,
            [.. ticks.Select(tick => new ChartTick(tick, YOf(tick)))],
            spots,
            PathOf(spots, offsets));
    }

    /// <summary>
    /// Round grid values around <paramref name="values"/>: steps of 1, 2, 2.5 or 5 times a power of ten, about four of
    /// them, never below 0 when no value is. A flat line gets room above and below.
    /// </summary>
    public static IReadOnlyList<decimal> Ticks(IReadOnlyList<decimal> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
        {
            return [];
        }

        var min = values.Min();
        var max = values.Max();
        if (min == max)
        {
            var room = min == 0m ? 1m : Math.Abs(min) / 10m;
            min -= room;
            max += room;
        }

        var step = NiceStep((max - min) / TargetTicks);
        var first = Math.Floor(min / step) * step;
        if (first < 0m && values.Min() >= 0m)
        {
            first = 0m;
        }

        var ticks = new List<decimal>();
        for (var tick = first; tick < max + step; tick += step)
        {
            ticks.Add(tick);
            if (tick >= max)
            {
                break;
            }
        }

        return ticks;
    }

    private static decimal NiceStep(decimal rough)
    {
        var magnitude = (decimal)Math.Pow(10, Math.Floor(Math.Log10((double)rough)));
        foreach (var factor in new[] { 1m, 2m, 2.5m, 5m, 10m })
        {
            if (factor * magnitude >= rough)
            {
                return factor * magnitude;
            }
        }

        return 10m * magnitude;
    }

    private static double Round(double value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);

    // A gap in the slots starts a new sub-path: the line does not claim a trend across periods without a value.
    private static string PathOf(List<ChartSpot> spots, List<int> offsets)
    {
        var path = new StringBuilder();
        for (var i = 0; i < spots.Count; i++)
        {
            path.Append(i == 0 ? "M" : offsets[i] - offsets[i - 1] > 1 ? " M" : " L").Append(' ')
                .Append(spots[i].X.ToString(CultureInfo.InvariantCulture)).Append(' ')
                .Append(spots[i].Y.ToString(CultureInfo.InvariantCulture));
        }

        return path.ToString();
    }
}
