using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Accessibility;
using NoMorePaper.Web.Client.Classification;
using NoMorePaper.Web.Client.Documents;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Contracts;

/// <summary>
/// <c>/vertraege</c>: the contracts of the account, the suggestions to check and the cost overview. Confirming and
/// discarding a suggestion happen in its card; after each the list is loaded again, the result is said, and focus goes
/// to a named place (<see cref="ContractFocus"/>).
/// </summary>
public sealed partial class ContractList
{
    private PendingFocus _focus = default!;
    private LiveRegion? _status;
    private LiveRegion? _error;
    private ContractListDto? _list;
    private IReadOnlyList<ContractSummaryDto> _suggestions = [];
    private IReadOnlyList<ContractSummaryDto> _confirmed = [];
    private IReadOnlyList<ContractSummaryDto> _shown = [];
    private CommodityDto? _filter;
    private Guid? _asking;
    private string? _loadError;
    private bool _loading = true;
    private bool _busy;

    [Inject] private IStringLocalizer<Strings> L { get; set; } = default!;

    [Inject] private ContractsApi Api { get; set; } = default!;

    [Inject] private TimeProvider Clock { get; set; } = default!;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Inject] private ILogger<ContractList> Logger { get; set; } = default!;

    private string? BusyAttribute => _busy ? "true" : null;

    protected override async Task OnInitializedAsync()
    {
        _focus = new PendingFocus(Js);
        await LoadAsync();
    }

    protected override Task OnAfterRenderAsync(bool firstRender) => _focus.ApplyAsync();

    private async Task LoadAsync()
    {
        _loadError = null;
        var result = await Api.ListAsync();
        _loading = false;
        if (!result.IsSuccess)
        {
            _loadError = result.Error;
            _asking = null;
            return;
        }

        _list = result.Value!;
        _suggestions = [.. _list.Contracts.Where(row => row.Contract.State == ContractStateDto.Suggested)];
        _confirmed = [.. _list.Contracts.Where(row => row.Contract.State != ContractStateDto.Suggested)];
        Filter();
        Logger.ContractsLoaded(_confirmed.Count, _suggestions.Count);
    }

    private void Filter() =>
        _shown = [.. _confirmed.Where(row => _filter is null || row.Contract.Commodity == _filter)];

    private async Task FilterChanged(ChangeEventArgs e)
    {
        _filter = Enum.TryParse<CommodityDto>(e.Value?.ToString(), out var commodity) ? commodity : null;
        Filter();
        Logger.ContractsFiltered(_shown.Count);
        await Announce(L[_shown.Count == 1 ? "CtCountContractsOne" : "CtCountContracts", _shown.Count].Value);
    }

    // "Erneut versuchen" disappears with the error, so focus must not stay on it.
    private async Task ReloadAsync()
    {
        _status?.Clear();
        _error?.Clear();
        _loading = true;
        await LoadAsync();
        _focus.On(_loadError is null ? ContractFocus.Heading : ContractFocus.Retry);
    }

    private void AskDiscard(ContractSummaryDto suggestion)
    {
        if (!_busy)
        {
            _asking = suggestion.Contract.Id;
        }
    }

    private void CancelDiscard()
    {
        var id = _asking;
        _asking = null;
        if (id is { } asked)
        {
            _focus.On(ContractFocus.Card(asked));
        }
    }

    private Task ConfirmAsync(ContractSummaryDto suggestion) =>
        RunAsync(suggestion, () => Api.ConfirmAsync(suggestion.Contract.Id), "CtConfirmedNote", confirmed: true, Logger.ContractConfirmed, "confirm");

    private Task DiscardAsync(ContractSummaryDto suggestion) =>
        RunAsync(suggestion, () => Api.DiscardAsync(suggestion.Contract.Id), "CtDiscardedNote", confirmed: false, Logger.ContractDiscarded, "discard");

    private async Task RunAsync(
        ContractSummaryDto suggestion, Func<Task<ApiResult<bool>>> call, string noteKey, bool confirmed, Action logged, string action)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _error?.Clear();
        var index = _suggestions.ToList().FindIndex(row => row.Contract.Id == suggestion.Contract.Id);
        var result = await call();
        if (result.IsSuccess)
        {
            _asking = null;
            logged();
        }
        else
        {
            Logger.ContractActionFailed(action);
        }

        // Loaded again either way: a refusal ("changed meanwhile") shows the contract as it is now.
        await LoadAsync();
        _busy = false;
        if (result.IsSuccess)
        {
            _focus.On(ContractFocus.AfterSuggestion([.. _suggestions.Select(row => row.Contract.Id)], index, confirmed, _loadError is not null));
            await Announce(L[noteKey].Value);
        }
        else if (_error is not null && result.Error is not null)
        {
            // The card may be gone after the reload (another member decided meanwhile): then focus goes to the next one.
            var ids = _suggestions.Select(row => row.Contract.Id).ToList();
            var stillThere = ids.Contains(suggestion.Contract.Id);
            if (!stillThere)
            {
                _asking = null;
            }

            _focus.On(stillThere && _loadError is null ? ContractFocus.Card(suggestion.Contract.Id) : ContractFocus.AfterSuggestion(ids, index, confirmed: false, _loadError is not null));
            await _error.Announce(result.Error);
        }
    }

    private async Task Announce(string message)
    {
        if (_status is not null)
        {
            await _status.Announce(message);
        }
    }

    // "5 Verträge, 2 Vorschläge zu prüfen, Kosten 2026: 2.184,60 €"; the cost only when one currency was booked this year.
    private string Summary()
    {
        var parts = new List<string>
        {
            L[_confirmed.Count == 1 ? "CtCountContractsOne" : "CtCountContracts", _confirmed.Count],
        };
        if (_suggestions.Count > 0)
        {
            parts.Add(L[_suggestions.Count == 1 ? "CtCountSuggestionsOne" : "CtCountSuggestions", _suggestions.Count]);
        }

        var year = Clock.GetLocalNow().Year;
        var table = ContractCostTable.From(_list!.Costs);
        var currencies = _list.Costs.Where(cost => cost.Year == year).Select(cost => cost.Cost.Currency).Distinct().ToList();
        if (currencies is [var currency] && table.TotalIn(year, currency) is { } total)
        {
            parts.Add(L["CtSummaryCost", year, ContractLabels.Amount(total, currency, CultureInfo.CurrentCulture)]);
        }

        return string.Join(", ", parts);
    }

    private string Price(TariffDto? tariff) => tariff is null
        ? L["CtPriceNone"]
        : $"{ContractLabels.WorkingPrice(tariff, CultureInfo.CurrentCulture)} + {ContractLabels.BasePrice(tariff, L[ContractLabels.BasisKey(tariff.BasePrice.Basis)], CultureInfo.CurrentCulture)}"
            + (tariff.NeedsReview ? $" ({L["CtToReview"]})" : string.Empty);

    private static string CancelUntil(ContractDto contract) =>
        contract.NextCancellation is { } window ? window.LastDay.ToString("d", CultureInfo.CurrentCulture) : "–";
}
