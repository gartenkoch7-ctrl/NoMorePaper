using Microsoft.JSInterop;
using NoMorePaper.Contracts.Accounts;
using NoMorePaper.Web.Client.Accessibility;

namespace NoMorePaper.Web.Client.Accounts;

public sealed partial class ApiTokensCard
{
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
            if (_parked is not null && token.Id == _secretId)
            {
                // Confirmed: the key that was set aside belonged to the revoked token and is not shown again.
                _parked = null;
                _secretId = null;
                Logger.ApiTokenSecretDismissed();
            }
            else
            {
                // Another token was revoked: the one-time key must not be lost, it comes back.
                _secret = _parked;
                _parked = null;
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
