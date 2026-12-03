using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Accessibility;
using NoMorePaper.Web.Client.Classification;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Readings;

public sealed partial class HaSourceCard
{
    private LiveRegion? _status;
    private LiveRegion? _error;
    private PendingFocus _focus = default!;
    private HaSourceDto? _source;
    private string? _loadError;
    private string _address = string.Empty;
    private string _token = string.Empty;
    private string[] _sensors = [];
    private HaSensorStatusDto? _connection;
    // Bumped when a choice was not stored, so the select is built again and shows what is stored.
    private int _selectVersion;
    private bool _addressInvalid;
    private bool _tokenInvalid;
    private bool _asking;
    private bool _busy;

    [Inject] private IStringLocalizer<Strings> L { get; set; } = default!;

    [Inject] private HomeAssistantApi Api { get; set; } = default!;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Inject] private ILogger<HaSourceCard> Logger { get; set; } = default!;

    // aria-disabled instead of disabled: a button that is busy keeps its focus and stays in the reading order.
    private string? Disabled => _busy ? "true" : null;

    protected override Task OnInitializedAsync()
    {
        _focus = new PendingFocus(Js);
        return LoadAsync();
    }

    protected override Task OnAfterRenderAsync(bool firstRender) => _focus.ApplyAsync();

    // What is picked in each select but not stored yet; storing is the button's job ("Zuordnen").
    private readonly Dictionary<Guid, string> _choices = [];

    private static string SensorId(Guid contractId) => $"ha-sensor-{contractId:N}";

    private static string AssignId(Guid contractId) => $"ha-assign-{contractId:N}";

    private string Chosen(HaMappingDto mapping) => _choices.TryGetValue(mapping.ContractId, out var picked) ? picked : mapping.Sensor ?? string.Empty;

    private void Choose(HaMappingDto mapping, string? sensor) => _choices[mapping.ContractId] = sensor ?? string.Empty;

    private IEnumerable<string> SensorsFor(HaMappingDto mapping) =>
        mapping.Sensor is { } own ? _sensors.Append(own).Distinct().Order(StringComparer.Ordinal) : _sensors;

    private async Task LoadAsync()
    {
        _loadError = null;
        var result = await Api.GetAsync();
        if (!result.IsSuccess || result.Value is null)
        {
            _loadError = result.Error ?? L["ErrorUnreachable"];
            Logger.HaCallFailed("load");
            return;
        }

        _source = result.Value;
        _address = _source.Address ?? string.Empty;
        Logger.HaSourceLoaded(_source.HasToken, _source.Mappings.Length);
    }

    private async Task RetryAsync()
    {
        await LoadAsync();
        _focus.On(_loadError is null ? "ha-address" : "ha-retry");
    }

    private void AddressChanged(string value)
    {
        _address = value;
        if (_addressInvalid)
        {
            _addressInvalid = false;
            _error?.Clear();
        }
    }

    private void TokenChanged(string value)
    {
        _token = value;
        if (_tokenInvalid)
        {
            _tokenInvalid = false;
            _error?.Clear();
        }
    }

    private async Task ShowErrorAsync(string message)
    {
        if (_error is not null)
        {
            await _error.Announce(message);
        }
    }

    private async Task AnnounceAsync(string message)
    {
        if (_status is not null)
        {
            await _status.Announce(message);
        }
    }
}
