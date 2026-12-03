using Microsoft.AspNetCore.Components;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Cancellation;
using NoMorePaper.Web.Client.Check24;

namespace NoMorePaper.Web.Client.Contracts;

/// <summary>"Tarife vergleichen": opens the CHECK24 dialog with the contract's values (docs/kb/check24.md).</summary>
public sealed partial class ContractDetail
{
    private Check24Dialog? _check24;
    private string? _postalCode;

    [Inject] private CancellationApi Addresses { get; set; } = default!;

    // The newest year with a known consumption; its unit is the meter's (kWh for electricity, m³ or kWh for gas).
    private decimal? YearlyConsumption => _detail?.Years.LastOrDefault(year => year.Consumption is not null)?.Consumption;

    private async Task CompareAsync()
    {
        if (_busy || _check24 is null || Contract is not { } contract)
        {
            return;
        }

        // The postcode is only read to prefill the dialog. A failure is not said: the dialog asks for it instead.
        _postalCode = null;
        if (contract.Commodity is CommodityDto.Electricity or CommodityDto.Gas)
        {
            var result = await Addresses.GetAddressesAsync();
            if (result.IsSuccess && result.Value is { } addresses)
            {
                _postalCode = (addresses.SupplyPoint ?? addresses.Sender)?.PostalCode;
            }
        }

        // The dialog reads its parameters when it opens, so the page must hand over the postcode first.
        StateHasChanged();
        await _check24.OpenAsync();
    }
}
