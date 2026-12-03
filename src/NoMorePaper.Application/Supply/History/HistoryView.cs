namespace NoMorePaper.Application.Supply.History;

/// <summary>Which figure the chart, the text summary and the change per row are about (Stitch 22d "Ansicht").</summary>
public enum HistoryView
{
    /// <summary>Gross working price per price unit.</summary>
    WorkingPrice,

    /// <summary>Gross price per price unit including the base price (ADR-0029).</summary>
    EffectivePrice,

    /// <summary>Consumption in the meter's unit.</summary>
    Consumption,
}
