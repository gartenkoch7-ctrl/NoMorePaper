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
    private string _name = string.Empty;
    private bool _includePrivate;
    private bool _nameInvalid;
    private bool _copied;
    private bool _busy;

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
        var result = await Api.CreateAsync(new ApiTokenCreateDto(ApiTokenName.Clean(_name), _includePrivate));
        if (!result.IsSuccess || result.Value is null)
        {
            _busy = false;
            _nameInvalid = result.Field == ApiTokensApi.NameField && !result.IsConflict;
            Logger.ApiTokenCallFailed("create");
            await ShowErrorAsync(L["ErrorPrefix", result.Error ?? L["ErrorUnreachable"]]);
            _focus.On(ApiTokenFocus.NameField);
            return;
        }

        Logger.ApiTokenCreated(_includePrivate);
        _secret = result.Value.Secret;
        _copied = false;
        _name = string.Empty;
        _includePrivate = false;
        await LoadAsync();
        _busy = false;
        _focus.On(ApiTokenFocus.CreatedHeading);
        await AnnounceAsync(L["TokCreatedNote"]);
    }

    private void AskRevoke(ApiTokenDto token)
    {
        if (_busy)
        {
            return;
        }

        // The question and the one-time key are never shown together: the key waits aside while the question is
        // open and comes back when it is cancelled.
        _parked ??= _secret;
        _secret = null;
        _error?.Clear();
        _status?.Clear();
        _revoking = token;
    }

    private void CancelRevoke()
    {
        if (_busy)
        {
            return;
        }

        if (_revoking is { } token)
        {
            _focus.On(ApiTokenFocus.Revoke(token.Id));
        }

        _revoking = null;
        _secret = _parked;
        _parked = null;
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

    private async Task RevokeAsync()
    {
        if (_busy || _revoking is not { } token)
        {
            return;
        }

        _busy = true;
        _status?.Clear();

        var before = _tokens?.Select(item => item.Id).ToList() ?? [];
        var result = await Api.RevokeAsync(token.Id);
        _revoking = null;
        if (result.IsSuccess)
        {
            Logger.ApiTokenRevoked();
            if (_parked is not null)
            {
                // Confirmed: the key that was set aside is not shown again.
                _parked = null;
                Logger.ApiTokenSecretDismissed();
            }
        }
        else
        {
            Logger.ApiTokenCallFailed("revoke");
            _secret = _parked;
            _parked = null;
        }

        // Also after a failure: the key may be gone already (revoked in another tab), and the list should say so.
        await LoadAsync();
        _busy = false;
        var after = _tokens?.Select(item => item.Id).ToList() ?? [];
        _focus.On(_loadError is not null
            ? ApiTokenFocus.Retry
            : ApiTokenFocus.AfterRevoke(before, after, token.Id));
        if (result.IsSuccess)
        {
            await AnnounceAsync(L["TokRevokedNote"]);
        }
        else
        {
            await ShowErrorAsync(L["ErrorPrefix", result.Error ?? L["ErrorUnreachable"]]);
        }
    }

    private async Task CopyAsync()
    {
        if (_secret is null)
        {
            return;
        }

        string message;
        try
        {
            await Js.InvokeVoidAsync("navigator.clipboard.writeText", _secret);
            _copied = true;
            message = L["TokCopied"];
            Logger.ApiTokenCopied();
        }
        catch (Exception ex) when (ex is JSException or InvalidOperationException)
        {
            // Clipboard access is refused outside secure contexts and by some browsers: the field stays selectable.
            _copied = false;
            Logger.ApiTokenCopyFailed(ex.GetType().Name);
            await Js.InvokeVoidAsync("nmpForms.focusById", ApiTokenFocus.Secret);
            message = L["TokCopyFailed"];
        }

        if (_copyStatus is not null)
        {
            await _copyStatus.Announce(message);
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
