using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Classification;
using NoMorePaper.Web.Client.Contracts;
using NoMorePaper.Web.Client.Localization;
using NoMorePaper.Web.Client.Readings;

namespace NoMorePaper.Web.Client.Pages;

/// <summary><c>/vertraege/{id}/messung</c>: hand form, meter photo and the latest values of a contract's meter.</summary>
public sealed partial class Measurement
{
    private ReadingForm? _form;
    private PendingFocus? _focus;
    private int _version;
    private int _attempt;
    private ContractReadingsDto? _data;
    private string? _loadError;
    private bool _loading = true;
    private IReadOnlyList<Design.BreadcrumbItem> _path = [];

    [Parameter] public Guid ContractId { get; set; }

    [Inject] private IStringLocalizer<Strings> L { get; set; } = default!;

    [Inject] private ReadingsApi Api { get; set; } = default!;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Inject] private ILogger<Measurement> Logger { get; set; } = default!;

    protected override async Task OnParametersSetAsync()
    {
        // Another contract must not show the previous one's values while it loads.
        _data = null;
        _loading = true;
        SetPath();
        await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        // Several loads can overlap (a save, a retry, another contract); only the newest answer may be shown.
        var version = ++_version;
        var result = await Api.GetAsync(ContractId);
        if (version != _version)
        {
            return;
        }

        _loading = false;
        if (!result.IsSuccess || result.Value is null)
        {
            // A new key per failure, so a second failure is inserted (and announced) again.
            _attempt++;
            // After a save the layout stays (the value is stored); only the list could not be refreshed.
            _loadError = result.Error ?? L["ErrorUnreachable"];
            Logger.ReadingsCallFailed("load");
            return;
        }

        _loadError = null;
        _data = result.Value;
        SetPath();
        Logger.ReadingsLoaded(_data.Recent.Length);
    }

    // Retry of the notice above the table: on success focus returns to the value field, else to the button.
    protected override Task OnAfterRenderAsync(bool firstRender) => _focus?.ApplyAsync() ?? Task.CompletedTask;

    private async Task RetryAsync()
    {
        await ReloadAsync();
        _focus ??= new PendingFocus(Js);
        _focus.On(_loadError is null ? "read-value" : "read-retry");
    }

    private void SetPath()
    {
        var contracts = new Design.BreadcrumbItem(L["NavContracts"], ContractLinks.List);
        var here = new Design.BreadcrumbItem(L["ReadTitle"], null);
        _path = _data is null
            ? [contracts, here]
            : [contracts, new Design.BreadcrumbItem($"{_data.Provider} – {L[ReadingLabels.CommodityKey(_data.Commodity)]}", ContractLinks.Of(ContractId)), here];
    }

    private Task CorrectAsync(decimal value)
    {
        _form?.Prefill(value);
        return Task.CompletedTask;
    }
}
