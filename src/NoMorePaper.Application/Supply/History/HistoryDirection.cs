namespace NoMorePaper.Application.Supply.History;

/// <summary>Where a figure went: "Gestiegen", "Gleich", "Gesunken".</summary>
public enum HistoryDirection
{
    /// <summary>Higher; shows as at least +0.1 %.</summary>
    Rose,

    /// <summary>Unchanged when rounded to 0.1 %.</summary>
    Same,

    /// <summary>Lower; shows as at most -0.1 %.</summary>
    Fell,
}
