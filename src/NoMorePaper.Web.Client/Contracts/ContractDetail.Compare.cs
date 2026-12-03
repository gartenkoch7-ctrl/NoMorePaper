using Microsoft.AspNetCore.Components;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Cancellation;
using NoMorePaper.Web.Client.Check24;

namespace NoMorePaper.Web.Client.Contracts;

/// <summary>"Tarife vergleichen": opens the CHECK24 dialog with the contract's values (docs/kb/check24.md).</summary>
public sealed partial class ContractDetail
{
    private Check24Dialog? _check24;
    private bool _comparing;

    [Inject] private CancellationApi Addresses { get; set; } = default!;

    // Only a full calendar year says what a year costs; the running year or one the contract began or ended in does not.
    // Without such a year the field stays empty and the dialog asks for the consumption by hand.
    private decimal? YearlyConsumption => _detail is { } detail && Contract is { } contract
        ? detail.Years.LastOrDefault(year => year.Consumption is not null && IsFullYear(year.Year, contract))?.Consumption
        : null;

    private bool IsFullYear(int year, ContractDto contract)
    {
        var today = DateOnly.FromDateTime(Clock.GetLocalNow().DateTime);
        var startsBefore = contract.Term is not { } term || term.Start <= new DateOnly(year, 1, 1);
        var endsAfter = contract.EndedOn is not { } ended || ended >= new DateOnly(year, 12, 31);
        return year < today.Year && startsBefore && endsAfter;
    }

    private async Task CompareAsync()
    {
        // A second click while the address is read must not open the dialog twice.
        if (_busy || _comparing || _check24 is null || Contract is not { } contract)
        {
            return;
        }

        _comparing = true;
        try
        {
            // The postcode is only read to prefill the dialog. A failure is not said: the dialog asks for it instead.
            string? postalCode = null;
            if (contract.Commodity is CommodityDto.Electricity or CommodityDto.Gas)
            {
                var result = await Addresses.GetAddressesAsync();
                if (result.IsSuccess && result.Value is { } addresses)
                {
                    postalCode = (addresses.SupplyPoint ?? addresses.Sender)?.PostalCode;
                }
            }

            await _check24.OpenAsync(postalCode);
        }
        finally
        {
            _comparing = false;
        }
    }
}
