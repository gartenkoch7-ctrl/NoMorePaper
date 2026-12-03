using System.Globalization;
using Microsoft.AspNetCore.Components;
using NoMorePaper.Contracts.Check24;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Documents;

namespace NoMorePaper.Web.Client.Check24;

// The dialog's values: every change asks the server for the address again; only the newest answer counts.
public sealed partial class Check24Dialog
{
    private Task OnCommodityChangedAsync(ChangeEventArgs args)
    {
        if (_form is null || !Enum.TryParse<CommodityDto>(args.Value?.ToString(), out var commodity) || !Enum.IsDefined(commodity))
        {
            return Task.CompletedTask;
        }

        _form.Commodity = commodity;
        return RefreshAsync();
    }

    private Task OnConsumptionInputAsync(ChangeEventArgs args)
    {
        _form?.ChangeConsumption(args.Value?.ToString() ?? string.Empty);
        return RefreshAsync();
    }

    private Task OnPostalCodeInputAsync(ChangeEventArgs args)
    {
        if (_form is not null)
        {
            _form.PostalCode = args.Value?.ToString() ?? string.Empty;
        }

        _postalCodeTyping = true;
        return RefreshAsync();
    }

    // Leaving the field (change): from now on a postcode that is too short is named as an error.
    private void OnPostalCodeChanged() => _postalCodeTyping = false;

    private async Task RefreshAsync()
    {
        if (_form is not { } form || _cts is not { } cts)
        {
            return;
        }

        var version = ++_version;
        _error = null;
        if (form.ToRequest(CultureInfo.CurrentCulture) is not { } request)
        {
            _link = null;
            _stale = false;
            return;
        }

        // Until the answer is here, the shown address may belong to the values before: the link waits.
        _stale = true;
        var result = await SendAsync(request, cts.Token);
        if (result is null || version != _version || !ReferenceEquals(form, _form))
        {
            return;
        }

        if (result.Value is not { } link)
        {
            _error = result.Error;
            _link = null;
            _stale = false;
            Logger.Check24LinkFailed(form.Commodity);
            StateHasChanged();
            return;
        }

        if (form.Apply(link, CultureInfo.CurrentCulture))
        {
            await RefreshAsync();
            return;
        }

        _link = link;
        _stale = false;
        StateHasChanged();
        await NoteOutcomeAsync(link);
    }

    private async Task<ApiResult<PriceComparisonLinkDto>?> SendAsync(PriceComparisonRequestDto request, CancellationToken ct)
    {
        try
        {
            return await Api.LinkAsync(request, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Closed meanwhile.
            return null;
        }
    }

    // Logs a commodity without comparison once, and says a change of the outcome aloud; the first answer is read
    // with the dialog, and an invalid value has its own error text at the field.
    private async Task NoteOutcomeAsync(PriceComparisonLinkDto link)
    {
        if (link.Outcome == PriceComparisonOutcomeDto.NoComparison && _rejectedLogged != link.Commodity)
        {
            _rejectedLogged = link.Commodity;
            Logger.Check24HandoffRejected(link.Commodity);
        }

        if (link.Outcome == PriceComparisonOutcomeDto.Invalid || link.Outcome == _announced)
        {
            return;
        }

        var first = _announced is null;
        _announced = link.Outcome;
        if (!first && _status is not null)
        {
            await _status.Announce(link.Outcome switch
            {
                PriceComparisonOutcomeDto.NoComparison => L["C24NoComparisonFor", CommodityName(link.Commodity)],
                PriceComparisonOutcomeDto.Fallback => L["C24FallbackAnnounced"],
                _ => L["C24PrefilledAnnounced"],
            });
        }
    }

    private static bool HasComparison(CommodityDto commodity) => commodity is CommodityDto.Electricity or CommodityDto.Gas;

    private string CommodityName(CommodityDto commodity) => L["C24Commodity" + commodity];
}
