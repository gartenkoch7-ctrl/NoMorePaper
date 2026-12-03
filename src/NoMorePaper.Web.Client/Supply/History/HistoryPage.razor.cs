using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Accessibility;
using NoMorePaper.Web.Client.Classification;
using NoMorePaper.Web.Client.Contracts;
using NoMorePaper.Web.Client.Design;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Supply.History;

/// <summary><c>/vertraege/{id}/verlauf</c>: summary, chart and table of a contract's prices and consumption.</summary>
public sealed partial class HistoryPage
{
    private PendingFocus _focus = default!;
    private LiveRegion? _status;
    private UtilityHistoryDto? _data;
    private HistoryFormat? _format;
    private HistoryTexts? _texts;
    private HistoryModel? _model;
    private string? _loadError;
    private bool _loading = true;
    private int _version;
    private HistoryRangeDto _range = HistoryRangeDto.ThreeYears;
    private HistoryViewDto _view = HistoryViewDto.WorkingPrice;
    private IReadOnlyList<BreadcrumbItem> _path = [];

    [Parameter] public Guid ContractId { get; set; }

    [Inject] private IStringLocalizer<Strings> L { get; set; } = default!;

    [Inject] private HistoryApi Api { get; set; } = default!;

    [Inject] private ILogger<HistoryPage> Logger { get; set; } = default!;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    private string Commodity => _data is null ? string.Empty : L[ContractLabels.CommodityKey(_data.Commodity)];

    private string Heading => _data is null ? L["HistCrumb"] : L["HistTitle", Commodity];

    private string Title => _data is null ? L["HistCrumb"] : L["HistPageTitle", Commodity, _data.Provider];

    protected override void OnInitialized() => _focus = new PendingFocus(Js);

    protected override Task OnAfterRenderAsync(bool firstRender) => _focus.ApplyAsync();

    protected override async Task OnParametersSetAsync()
    {
        _data = null;
        _loading = true;
        SetPath();
        await LoadAsync();
    }

    /// <returns>Whether this answer was shown: <c>false</c> when a newer choice overtook it or it failed.</returns>
    private async Task<bool> LoadAsync()
    {
        var version = ++_version;
        var result = await Api.GetAsync(ContractId, _range, _view);
        if (version != _version)
        {
            // A newer choice was made meanwhile; its answer counts, not this one.
            return false;
        }

        _loading = false;
        if (!result.IsSuccess || result.Value is null)
        {
            _loadError = result.Error ?? L["ErrorUnreachable"];
            Logger.HistoryLoadFailed();
            return false;
        }

        _loadError = null;
        _data = result.Value;
        _format = new HistoryFormat(_data, CultureInfo.CurrentCulture);
        _texts = new HistoryTexts(L, _format, _data);
        _model = new HistoryModel(_data, _format, _texts);
        SetPath();
        Logger.HistoryLoaded(_data.Range, _data.View, _model.Rows.Count, _model.Points.Count);
        if (!_model.HasChart)
        {
            Logger.HistoryEmpty(_data.View, _model.Points.Count);
        }

        return true;
    }

    private async Task RangeChangedAsync(ChangeEventArgs e)
    {
        if (Enum.TryParse<HistoryRangeDto>(e.Value?.ToString(), out var range) && range != _range)
        {
            _range = range;
            await ChangedAsync();
        }
    }

    private async Task ViewChangedAsync(ChangeEventArgs e)
    {
        if (Enum.TryParse<HistoryViewDto>(e.Value?.ToString(), out var view) && view != _view)
        {
            _view = view;
            await ChangedAsync();
        }
    }

    private async Task ChangedAsync()
    {
        // Only the answer that is shown is announced; one overtaken by a newer choice says nothing.
        if (await LoadAsync() && _status is not null && _data is { } shown)
        {
            await _status.Announce(L["HistUpdated", L["HistRange" + shown.Range], L["HistView" + shown.View]]);
        }
    }

    // The button vanishes when it worked: focus goes to the heading (and the live region says so), else it stays put.
    private async Task RetryAsync()
    {
        // Loading state first: the old error goes away and a repeated one is inserted anew, so it is announced again.
        _loading = true;
        var mine = _version + 1;
        await ChangedAsync();
        if (mine != _version)
        {
            // A newer choice overtook this retry; the focus stays where the user put it.
            return;
        }

        _focus.On(_loadError is null ? "hist-heading" : "hist-retry");
    }

    private void SetPath()
    {
        var crumb = new BreadcrumbItem(L["HistCrumb"], null);
        _path = _data is null
            ? [new BreadcrumbItem(L["NavContracts"], ContractLinks.List), crumb]
            : [new BreadcrumbItem(L["NavContracts"], ContractLinks.List), new BreadcrumbItem($"{_data.Provider} – {Commodity}", ContractLinks.Of(ContractId)), crumb];
    }
}
