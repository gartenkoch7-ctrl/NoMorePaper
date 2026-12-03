namespace NoMorePaper.Application.Supply.History;

/// <summary>One point of the history: its figures and the change of the selected figure over the point before.</summary>
/// <param name="Change">Over the last earlier point that has the figure; <c>null</c> for the first one and without the figure.</param>
public sealed record HistoryPoint(PeriodFigures Figures, HistoryChange? Change);
