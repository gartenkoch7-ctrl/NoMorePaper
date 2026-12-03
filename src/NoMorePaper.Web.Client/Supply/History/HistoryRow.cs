using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Web.Client.Supply.History;

/// <summary>One row of the history table, every cell already written; <c>null</c> cells say "keine Angabe".</summary>
/// <param name="Period">"Dezember 2026", for the running period with its last day (<see cref="HistoryTexts.RowPeriod"/>).</param>
/// <param name="Change">"Gestiegen (+2,2 %)" and so on (<see cref="HistoryTexts.Change"/>); <c>null</c> without the figure.</param>
/// <param name="Direction">The direction of the change, for its symbol; <c>null</c> without a change.</param>
public sealed record HistoryRow(
    DateOnly From,
    string Period,
    string? WorkingPrice,
    string? BasePrice,
    string? EffectivePrice,
    string? Consumption,
    string? Cost,
    string? Change,
    HistoryDirectionDto? Direction,
    bool NeedsReview);
