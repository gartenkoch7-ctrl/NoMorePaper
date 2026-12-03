namespace NoMorePaper.Web.Client.Supply.History;

/// <summary>The geometry of the history chart (<see cref="ChartGeometry.For"/>), in SVG pixels.</summary>
/// <param name="Ticks">Grid lines with their values, lowest first.</param>
/// <param name="Spots">One per value, in order.</param>
/// <param name="Path">The line through all spots (SVG path data).</param>
public sealed record ChartLayout(
    double Width,
    double Height,
    double PlotLeft,
    double PlotTop,
    double PlotRight,
    double PlotBottom,
    IReadOnlyList<ChartTick> Ticks,
    IReadOnlyList<ChartSpot> Spots,
    string Path);
