using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Supply.History;

/// <summary>The history chart: geometry from <see cref="ChartGeometry"/>, keys from <see cref="ChartKeys"/>.</summary>
public sealed partial class HistoryChart
{
    private ElementReference[] _refs = [];
    private IReadOnlyList<ChartPoint>? _drawn;
    private int _active;
    private int? _focused;
    private int? _hovered;
    private bool _focusPending;

    /// <summary>The rows and points of the history; a new instance starts again at the first point.</summary>
    [Parameter, EditorRequired] public HistoryModel Model { get; set; } = default!;

    [Parameter, EditorRequired] public HistoryFormat Format { get; set; } = default!;

    [Parameter, EditorRequired] public HistoryViewDto View { get; set; }

    [Parameter, EditorRequired] public HistoryStepDto Step { get; set; }

    /// <summary>The chart's accessible name (<see cref="HistoryTexts.ChartName"/>).</summary>
    [Parameter, EditorRequired] public string Name { get; set; } = string.Empty;

    /// <summary>Id of the keyboard hint, the chart's description.</summary>
    [Parameter, EditorRequired] public string HintId { get; set; } = string.Empty;

    [Inject] private IStringLocalizer<Strings> L { get; set; } = default!;

    [Inject] private ILogger<HistoryChart> Logger { get; set; } = default!;

    private IReadOnlyList<ChartPoint> Points => Model.Points;

    private ChartLayout Layout { get; set; } = ChartGeometry.For([]);

    private string RoleName => L["HistPointRole"];

    private string AxisTitle => L[Step == HistoryStepDto.Year ? "HistAxisYear" : "HistAxisMonth"];

    private int? Shown => _focused ?? _hovered;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_drawn, Points))
        {
            return;
        }

        _drawn = Points;
        _refs = new ElementReference[Points.Count];
        _active = 0;
        _focused = null;
        _hovered = null;
        Layout = ChartGeometry.For([.. Points.Select(point => point.Raw)], [.. Points.Select(point => point.Slot)]);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusPending && _active < _refs.Length)
        {
            _focusPending = false;
            await _refs[_active].FocusAsync();
        }
    }

    private void OnKey(KeyboardEventArgs e, int index)
    {
        // Alt+Left is "back" in the browser; keys with a modifier belong to the browser and the screen reader.
        var next = e.AltKey || e.CtrlKey || e.MetaKey ? index : ChartKeys.Next(index, Points.Count, e.Key);
        if (next == index)
        {
            return;
        }

        _active = next;
        _focusPending = true;
        Logger.HistoryChartKey(e.Key, next, Points.Count);
    }

    private void Focused(int index)
    {
        _active = index;
        _focused = index;
    }

    private void Hover(int? index) => _hovered = index;

    // Moving from point to point also passes here; the next point's focus event sets it again.
    private void FocusOut() => _focused = null;

    private string Overlay(int index)
    {
        var point = Points[index];
        return $"{point.Name} · {Model.Rows[point.Row].Change}";
    }
}
