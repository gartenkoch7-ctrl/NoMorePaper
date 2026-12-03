namespace NoMorePaper.Web.Client.Supply.History;

/// <summary>One point of the history chart.</summary>
/// <param name="Row">Index of its row in the table: the same period, the same digits.</param>
/// <param name="Slot">Position on the x axis: the month (or year) of the period counted from year 0, so a period without a value is a gap.</param>
/// <param name="Axis">Label under the x axis, e.g. "Jan 24".</param>
/// <param name="Value">The figure as written over the point and in the table, e.g. "27,8".</param>
/// <param name="Raw">The figure itself, for the geometry.</param>
/// <param name="Name">What a screen reader says, e.g. "Januar 2024, 27,8 ct/kWh, Arbeitspreis".</param>
public sealed record ChartPoint(int Row, int Slot, string Axis, string Value, decimal Raw, string Name);
