namespace NoMorePaper.Web.Client.Supply.History;

/// <summary>A grid line of the history chart: its value and where it is drawn.</summary>
public sealed record ChartTick(decimal Value, double Y);
