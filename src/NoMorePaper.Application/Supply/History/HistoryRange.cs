namespace NoMorePaper.Application.Supply.History;

/// <summary>How far back the history of a contract reaches (Stitch 22d "Zeitraum").</summary>
public enum HistoryRange
{
    /// <summary>The last 12 calendar months, the current one included.</summary>
    TwelveMonths,

    /// <summary>The last 36 calendar months, the current one included.</summary>
    ThreeYears,

    /// <summary>Everything from the first known price or meter value; per year when that spans more than 36 months.</summary>
    All,
}
