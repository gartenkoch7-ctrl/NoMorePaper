using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using NoMorePaper.Contracts.Accounts;
using NoMorePaper.Web.Client.Accessibility;
using NoMorePaper.Web.Client.Classification;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Accounts;

public sealed partial class ApiTokensCard
{
    private LiveRegion? _status;
    private LiveRegion? _error;
    private LiveRegion? _copyStatus;
    private PendingFocus _focus = default!;
    private ApiTokenDto[]? _tokens;
    private ApiTokenDto? _revoking;
    private string? _loadError;
    private string? _secret;
    private string? _parked;
    private Guid? _secretId;
    private string _name = string.Empty;
    private bool _includePrivate;
    private ApiTokenScopeDto _scope = ApiTokenScopeDto.Read;
    private bool _nameInvalid;
    private bool _copied;
    private bool _busy;

    /// <summary>Resource key of the card heading; the meter-source page names the card after its purpose (Stitch 22h).</summary>
    [Parameter] public string HeadingKey { get; set; } = "TokHeading";

    [Inject] private IStringLocalizer<Strings> L { get; set; } = default!;

    [Inject] private ApiTokensApi Api { get; set; } = default!;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Inject] private ILogger<ApiTokensCard> Logger { get; set; } = default!;

    // aria-disabled instead of disabled: a button that is busy keeps its focus and stays in the reading order.
    private string? Disabled => _busy ? "true" : null;

    protected override Task OnInitializedAsync()
    {
        _focus = new PendingFocus(Js);
        return LoadAsync();
    }

    protected override Task OnAfterRenderAsync(bool firstRender) => _focus.ApplyAsync();

    private static string ScopeKey(ApiTokenScopeDto scope) => scope == ApiTokenScopeDto.WriteReadings ? "TokScopeWriteShort" : "TokScopeReadShort";

    private static string Day(DateTimeOffset value) => value.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);

    // "Erneut versuchen": the same reload, but not while another call is under way.
    private async Task RetryAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        await LoadAsync();
        _busy = false;
        _focus.On(_loadError is null ? ApiTokenFocus.NameField : ApiTokenFocus.Retry);
    }

    private async Task LoadAsync()
    {
        _loadError = null;
        var result = await Api.ListAsync();
        if (!result.IsSuccess || result.Value is null)
        {
            _loadError = result.Error ?? L["ErrorUnreachable"];
            Logger.ApiTokenCallFailed("list");
            return;
        }

        _tokens = result.Value;
        Logger.ApiTokensLoaded(_tokens.Length);
    }

    private async Task CreateAsync()
    {
        if (_busy)
        {
            return;
        }

        _error?.Clear();
        _status?.Clear();
        _revoking = null;
        _secret ??= _parked;
        _parked = null;
        _nameInvalid = !ApiTokenName.IsValid(_name);
        if (_nameInvalid)
        {
            await ShowErrorAsync(L["ErrorPrefix", L["TokErrorName"]]);
            _focus.On(ApiTokenFocus.NameField);
            return;
        }

        _busy = true;
        var result = await Api.CreateAsync(new ApiTokenCreateDto(ApiTokenName.Clean(_name), _includePrivate && _scope == ApiTokenScopeDto.Read, _scope));
        if (!result.IsSuccess || result.Value is null)
        {
            _busy = false;
            _nameInvalid = result.Field == ApiTokensApi.NameField && !result.IsConflict;
            Logger.ApiTokenCallFailed("create");
            await ShowErrorAsync(L["ErrorPrefix", result.Error ?? L["ErrorUnreachable"]]);
            _focus.On(ApiTokenFocus.NameField);
            return;
        }

        Logger.ApiTokenCreated(_includePrivate && _scope == ApiTokenScopeDto.Read);
        _secret = result.Value.Secret;
        _secretId = result.Value.Token.Id;
        _copied = false;
        _name = string.Empty;
        _includePrivate = false;
        _scope = ApiTokenScopeDto.Read;
        await LoadAsync();
        _busy = false;
        _focus.On(ApiTokenFocus.CreatedHeading);
        await AnnounceAsync(L["TokCreatedNote"]);
    }

    private void NameChanged(string value)
    {
        _name = value;
        if (_nameInvalid)
        {
            _nameInvalid = false;
            _error?.Clear();
        }
    }
}
