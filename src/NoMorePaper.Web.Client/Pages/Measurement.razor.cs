using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Localization;
using NoMorePaper.Web.Client.Readings;

namespace NoMorePaper.Web.Client.Pages;

/// <summary><c>/vertraege/{id}/messung</c>: hand form, meter photo and the latest values of a contract's meter.</summary>
public sealed partial class Measurement
{
    private ReadingForm? _form;
    private ContractReadingsDto? _data;
    private string? _loadError;
    private bool _loading = true;
    private IReadOnlyList<Design.BreadcrumbItem> _path = [];

    [Parameter] public Guid ContractId { get; set; }

    [Inject] private IStringLocalizer<Strings> L { get; set; } = default!;

    [Inject] private ReadingsApi Api { get; set; } = default!;

    [Inject] private ILogger<Measurement> Logger { get; set; } = default!;

    protected override async Task OnParametersSetAsync()
    {
        _path = [new Design.BreadcrumbItem(L["NavContracts"], "vertraege"), new Design.BreadcrumbItem(L["ReadTitle"], null)];
        await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        var result = await Api.GetAsync(ContractId);
        _loading = false;
        if (!result.IsSuccess || result.Value is null)
        {
            _loadError = result.Error ?? L["ErrorUnreachable"];
            Logger.ReadingsCallFailed("load");
            return;
        }

        _loadError = null;
        _data = result.Value;
        Logger.ReadingsLoaded(_data.Recent.Length);
    }

    private Task CorrectAsync(decimal value)
    {
        _form?.Prefill(value);
        return Task.CompletedTask;
    }
}
