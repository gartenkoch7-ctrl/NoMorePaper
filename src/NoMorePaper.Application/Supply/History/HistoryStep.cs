namespace NoMorePaper.Application.Supply.History;

/// <summary>What one point of the history covers.</summary>
public enum HistoryStep
{
    /// <summary>A calendar month.</summary>
    Month,

    /// <summary>A calendar year: "All" over more than <see cref="HistoryPeriods.MaxMonths"/> months.</summary>
    Year,
}
