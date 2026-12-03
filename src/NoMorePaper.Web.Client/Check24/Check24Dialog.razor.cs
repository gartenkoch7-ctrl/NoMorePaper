using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using NoMorePaper.Contracts.Check24;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Accessibility;

namespace NoMorePaper.Web.Client.Check24;

/// <summary>
/// The CHECK24 dialog. The host page renders it once, passes the contract's values and calls <see cref="OpenAsync"/>
/// from its "Tarife vergleichen" button (docs/kb/check24.md). The values are read when it opens; the user may change
/// them in the dialog. Every change asks the server for the address again, and the link is only active while the
/// shown address belongs to the values shown.
/// </summary>
public sealed partial class Check24Dialog : IAsyncDisposable
{
    private const string ModulePath = "./js/check24/check24-dialog.js";

    private ElementReference _dialog;
    private LiveRegion? _status;
    private IJSObjectReference? _module;
    private DotNetObjectReference<Check24Dialog>? _self;
    private CancellationTokenSource? _cts;
    private Check24Form? _form;
    private PriceComparisonLinkDto? _link;
    private PriceComparisonOutcomeDto? _announced;
    private CommodityDto? _rejectedLogged;
    private string? _error;
    private bool _stale;
    private bool _isOpen;
    private bool _opened;
    private bool _postalCodeTyping;
    private int _version;

    [Inject] private Check24Api Api { get; set; } = default!;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Inject] private ILogger<Check24Dialog> Logger { get; set; } = default!;

    /// <summary>Unique id on the page; the dialog's elements get ids starting with it.</summary>
    [Parameter] public string Id { get; set; } = "check24";

    /// <summary>The contract's commodity; water and district heating show that there is no comparison.</summary>
    [Parameter, EditorRequired] public CommodityDto Commodity { get; set; }

    /// <summary>The contract's yearly consumption in <see cref="ConsumptionUnit"/>; <c>null</c> while unknown.</summary>
    [Parameter] public decimal? YearlyConsumption { get; set; }

    /// <summary>Unit of <see cref="YearlyConsumption"/>; gas in m³ is converted to kWh by the server.</summary>
    [Parameter] public UnitDto ConsumptionUnit { get; set; } = UnitDto.KilowattHour;

    /// <summary>Calorific value × condition factor from the gas bill; <c>null</c> uses 10 kWh per m³ and says so.</summary>
    [Parameter] public decimal? KilowattHoursPerCubicMetre { get; set; }

    /// <summary>Postcode of the supply point (the account's address); <c>null</c> lets the user type it in.</summary>
    [Parameter] public string? PostalCode { get; set; }

    /// <summary>Called after the dialog closed (Escape, "Abbrechen" or the link) and the focus went back.</summary>
    [Parameter] public EventCallback OnClosed { get; set; }

    private string TitleId => Id + "-title";

    private bool ConsumptionInvalid => _form is { ConsumptionUnreadable: true }
        || (!_stale && _link is { Problem: PriceComparisonProblemDto.Consumption });

    // While digits are being typed, a postcode that is only too short is not an error yet: no "Fehler" per keystroke.
    private bool PostalCodeInvalid => !_stale && _link is { Problem: PriceComparisonProblemDto.PostalCode }
        && !(_postalCodeTyping && _form is { } form && form.PostalCode.Trim() is { Length: < 5 } typed && typed.All(char.IsAsciiDigit));

    private string? ShownAddress => _link?.Address?.OriginalString;

    private bool CanOpen => !_stale && _error is null && _form is { ConsumptionUnreadable: false } form
        && _link is { Address: not null, Outcome: PriceComparisonOutcomeDto.Prefilled or PriceComparisonOutcomeDto.Fallback } link
        && link.Commodity == form.Commodity;

    /// <summary>Opens the dialog with the current parameters; <paramref name="postalCode"/> replaces <see cref="PostalCode"/> for this opening (a host that reads it at the click). The focus goes to its heading.</summary>
    public async Task OpenAsync(string? postalCode = null)
    {
        if (_isOpen)
        {
            return;
        }

        _form = Check24Form.Start(Commodity, YearlyConsumption, ConsumptionUnit, KilowattHoursPerCubicMetre, postalCode ?? PostalCode, CultureInfo.CurrentCulture);
        _link = null;
        _error = null;
        _announced = null;
        _rejectedLogged = null;
        _opened = false;
        _postalCodeTyping = false;
        _status?.Clear();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        _isOpen = true;
        Logger.Check24HandoffShown(Commodity);
        StateHasChanged();
        try
        {
            _module ??= await Js.InvokeAsync<IJSObjectReference>("import", ModulePath);
            _self ??= DotNetObjectReference.Create(this);
            await _module.InvokeVoidAsync("open", _dialog, TitleId, _self);
        }
        catch (JSException exception)
        {
            Logger.Check24DialogFailed(exception.GetType().Name);
            _isOpen = false;
            _form = null;
            return;
        }

        await RefreshAsync();
    }

    /// <summary>The dialog closed, however it happened; check24-dialog.js has moved the focus back already.</summary>
    [JSInvokable]
    public async Task OnDialogClosed()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        await (_cts?.CancelAsync() ?? Task.CompletedTask);
        if (!_opened && _form is { } form)
        {
            Logger.Check24HandoffCancelled(form.Commodity);
        }

        _form = null;
        _link = null;
        StateHasChanged();
        await OnClosed.InvokeAsync();
    }

    private async Task CloseAsync()
    {
        if (_module is null)
        {
            return;
        }

        try
        {
            await _module.InvokeVoidAsync("close", _dialog);
        }
        catch (JSException exception)
        {
            Logger.Check24DialogFailed(exception.GetType().Name);
        }
    }

    private async Task OnOpenedAsync()
    {
        if (_form is { } form && _link is { } link)
        {
            Logger.Check24HandoffOpened(form.Commodity, link.Outcome);
        }

        _opened = true;

        // The browser follows the link after the click event is done; closing first could take the link away.
        await Task.Yield();
        await CloseAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_cts is not null)
        {
            await _cts.CancelAsync();
            _cts.Dispose();
            _cts = null;
        }

        if (_module is not null)
        {
            try
            {
                await _module.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
                // The app is closing.
            }

            _module = null;
        }

        _self?.Dispose();
        _self = null;
    }
}
