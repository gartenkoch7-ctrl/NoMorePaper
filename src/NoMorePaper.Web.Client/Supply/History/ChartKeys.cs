namespace NoMorePaper.Web.Client.Supply.History;

/// <summary>
/// Keyboard rules of the history chart's points (one tab stop, roving tabindex): arrow keys step to the neighbour and
/// stop at the ends, Home and End jump to the first and last point. Pure, so it can be tested.
/// </summary>
public static class ChartKeys
{
    /// <summary>The keys the chart handles; the browser must not also scroll on them (wwwroot/js/history/history-chart.js).</summary>
    public static readonly IReadOnlySet<string> Handled = new HashSet<string>(StringComparer.Ordinal)
    {
        "ArrowLeft", "ArrowRight", "ArrowUp", "ArrowDown", "Home", "End",
    };

    /// <summary>The point a key moves to; any other key, and a step past an end, keeps <paramref name="current"/>.</summary>
    public static int Next(int current, int count, string key)
    {
        if (count <= 0)
        {
            return current;
        }

        var next = key switch
        {
            "ArrowRight" or "ArrowDown" => current + 1,
            "ArrowLeft" or "ArrowUp" => current - 1,
            "Home" => 0,
            "End" => count - 1,
            _ => current,
        };
        return Math.Clamp(next, 0, count - 1);
    }
}
