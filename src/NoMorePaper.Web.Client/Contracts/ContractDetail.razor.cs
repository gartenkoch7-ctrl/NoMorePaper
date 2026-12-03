using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Web.Client.Accessibility;
using NoMorePaper.Web.Client.Classification;
using NoMorePaper.Web.Client.Documents;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Contracts;

/// <summary>
/// <c>/vertraege/{id}</c>: one contract with its facts, current price, costs, documents and actions. Every call reloads
/// the contract, says the result in the live region and puts focus at a named place (<see cref="ContractFocus"/>).
/// </summary>
public sealed partial class ContractDetail
{
    private PendingFocus _focus = default!;
    private LiveRegion? _status;
    private LiveRegion? _error;
    private ContractDetailDto? _detail;
    private string? _loadError;
    private bool _loading = true;
    private bool _busy;
    private bool _editing;
    private bool _ending;
    private bool _asking;
    private DateOnly? _lastDay;

    [Parameter] public Guid Id { get; set; }

    [Inject] private IStringLocalizer<Strings> L { get; set; } = default!;

    [Inject] private ContractsApi Api { get; set; } = default!;

    [Inject] private DocumentApi Documents { get; set; } = default!;

    [Inject] private TimeProvider Clock { get; set; } = default!;

    [Inject] private NavigationManager Navigation { get; set; } = default!;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Inject] private ILogger<ContractDetail> Logger { get; set; } = default!;

    private string? BusyAttribute => _busy ? "true" : null;

    private ContractDto? Contract => _detail?.Contract;

    protected override async Task OnParametersSetAsync()
    {
        _focus ??= new PendingFocus(Js);
        _loading = true;
        _editing = false;
        _ending = false;
        _asking = false;
        _linking = false;
        _picked = string.Empty;
        await LoadAsync();
        // The loading heading was replaced; focus must not fall to the body.
        _focus.On(_loadError is null ? ContractFocus.Heading : ContractFocus.Retry);
    }

    protected override Task OnAfterRenderAsync(bool firstRender) => _focus.ApplyAsync();

    private async Task LoadAsync()
    {
        _loadError = null;
        var result = await Api.GetAsync(Id);
        _loading = false;
        if (!result.IsSuccess)
        {
            _loadError = result.Error;
            return;
        }

        _detail = result.Value!;
        Logger.ContractLoaded(_detail.Documents.Count, _detail.Years.Count);
    }

    private async Task ReloadAsync()
    {
        _status?.Clear();
        _error?.Clear();
        _loading = true;
        await LoadAsync();
        _focus.On(_loadError is null ? ContractFocus.Heading : ContractFocus.Retry);
    }

    // Runs one call, then loads the contract again either way: a refusal ("changed meanwhile") shows it as it is now.
    private async Task<bool> RunAsync(Func<Task<ApiResult<bool>>> call, string noteKey, string focusId, Action logged, string action)
    {
        if (_busy)
        {
            return false;
        }

        _busy = true;
        _error?.Clear();
        var result = await call();
        if (result.IsSuccess)
        {
            logged();
        }
        else
        {
            Logger.ContractActionFailed(action);
        }

        await LoadAsync();
        _busy = false;
        await Report(result.Error, noteKey, focusId);
        return result.IsSuccess;
    }

    private async Task Report(string? error, string noteKey, string focusId)
    {
        _focus.On(_loadError is null ? focusId : ContractFocus.Retry);
        if (error is null)
        {
            if (_status is not null)
            {
                await _status.Announce(L[noteKey].Value);
            }
        }
        else if (_error is not null)
        {
            await _error.Announce(error);
        }
    }

    private async Task ConfirmAsync() =>
        await RunAsync(() => Api.ConfirmAsync(Id), "CtConfirmedNote", ContractFocus.Heading, Logger.ContractConfirmed, "confirm");

    private async Task DiscardAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        var result = await Api.DiscardAsync(Id);
        _busy = false;
        if (result.IsSuccess)
        {
            Logger.ContractDiscarded();
            Navigation.NavigateTo(ContractLinks.List);
            return;
        }

        // Refused (e.g. confirmed meanwhile): close the question and show the contract as it is now.
        Logger.ContractActionFailed("discard");
        _asking = false;
        _busy = true;
        await LoadAsync();
        _busy = false;
        await Report(result.Error, "CtDiscardedNote", ContractFocus.Heading);
    }

    private void AskDiscard() => _asking = !_busy;

    private void CancelDiscard()
    {
        _asking = false;
        _focus.On(ContractFocus.Heading);
    }

    private void StartEdit()
    {
        _editing = true;
        _ending = false;
    }

    private void StopEdit()
    {
        _editing = false;
        _focus.On(ContractFocus.EditAction);
    }

    private async Task SaveAsync(ContractSaveDto save)
    {
        // The form stays open after a refusal, so what was typed is not lost.
        var saved = await RunAsync(() => Api.EditAsync(Id, save), "CtSavedNote", ContractFocus.EditAction, Logger.ContractChanged, "edit");
        _editing = !saved && _editing;
    }

    private void StartEnd()
    {
        _ending = true;
        _editing = false;
        _lastDay = DateOnly.FromDateTime(Clock.GetLocalNow().DateTime);
    }

    private void StopEnd()
    {
        _ending = false;
        _focus.On(ContractFocus.EndAction);
    }

    private async Task EndAsync()
    {
        if (_lastDay is not { } day)
        {
            // Said and focused, so an empty date is not a silent click.
            _focus.On("ct-end-day");
            if (_error is not null)
            {
                await _error.Announce(L["CtEndDayMissing"].Value);
            }

            return;
        }

        var ended = await RunAsync(() => Api.EndAsync(Id, day), "CtEndedNote", ContractFocus.Heading, Logger.ContractEnded, "end");
        _ending = !ended && _ending;
    }

    private async Task SetDeadlineAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _error?.Clear();
        var result = await Api.SetCancellationDeadlineAsync(Id);
        if (result.IsSuccess)
        {
            Logger.ContractCancellationDeadlineSet();
        }
        else
        {
            Logger.ContractActionFailed("deadline");
        }

        await LoadAsync();
        _busy = false;
        await Report(result.Error, "CtDeadlineNote", result.IsSuccess ? ContractFocus.DeadlineNote : ContractFocus.DeadlineAction);
    }

    // Other tracks of M6 own these actions; until they exist the button says so instead of doing nothing.
    private async Task PlaceholderAsync(string action)
    {
        Logger.ContractPlaceholderUsed(action);
        if (_status is not null)
        {
            await _status.Announce(L["CtPlaceholderNote"].Value);
        }
    }

    private static string Date(DateOnly day) => day.ToString("d", CultureInfo.CurrentCulture);
}
