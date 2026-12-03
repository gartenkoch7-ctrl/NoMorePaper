using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MudBlazor;
using NoMorePaper.Contracts.Calendar;
using NoMorePaper.Web.Client.Accessibility;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Calendar;

/// <summary>
/// "iCloud-Kalender" of the deadline settings (Stitch 18): loads the state, connects with Apple ID and
/// app-specific password (checked by iCloud before anything is stored), connects again with a new password after
/// a rejected sign-in and disconnects after a question. The
/// password lives only in the field until it is sent; it is cleared after every attempt.
/// </summary>
public sealed partial class CalendarSection
{
    private const string AppleIdId = "cal-apple-id";
    private const string PasswordId = "cal-password";
    private const string DisconnectId = "cal-disconnect";

    private CalendarConnectionDto? _state;
    private LiveRegion? _status;
    private LiveRegion? _error;
    private string? _loadError;
    private string? _focusId;
    private string? _invalidField;
    private string _appleId = string.Empty;
    private string _password = string.Empty;
    private bool _loading = true;
    private bool _busy;
    private bool _confirming;

    [Inject] private IStringLocalizer<Strings> L { get; set; } = default!;

    [Inject] private CalendarApi Api { get; set; } = default!;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Inject] private ILogger<CalendarSection> Logger { get; set; } = default!;

    private bool Connected => _state is { Status: not CalendarStatusDto.NotConnected };

    // After a refused sign-in only a new password helps: the form replaces the problem line.
    private bool Rejected => _state?.Status == CalendarStatusDto.AuthFailed;

    // The pill says what is the matter, not just "connected": paused (iCloud asked for a break) or disturbed.
    private string StatusKey => _state?.Status switch
    {
        CalendarStatusDto.AuthFailed => "CalStatusRejected",
        CalendarStatusDto.Throttled => "CalStatusThrottled",
        CalendarStatusDto.Failing => "CalStatusFailing",
        _ => Connected ? "CalStatusOk" : "CalStatusNone",
    };

    private string StatusIcon => _state?.Status switch
    {
        CalendarStatusDto.AuthFailed or CalendarStatusDto.Failing => Icons.Material.Outlined.WarningAmber,
        CalendarStatusDto.Throttled => Icons.Material.Outlined.Schedule,
        _ => Connected ? Icons.Material.Outlined.CheckCircle : Icons.Material.Outlined.LinkOff,
    };

    private string? ProblemKey => _state?.Status switch
    {
        CalendarStatusDto.Throttled => "CalProblemThrottled",
        CalendarStatusDto.Failing => "CalProblemFailing",
        _ => null,
    };

    private string? ProblemIcon => _state?.Status == CalendarStatusDto.Throttled ? Icons.Material.Outlined.Schedule : null;

    protected override Task OnInitializedAsync() => LoadAsync();

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusId is not { } id)
        {
            return;
        }

        _focusId = null;
        await Js.InvokeVoidAsync("nmpForms.focusById", id);
    }

    // In the reader's own culture and time zone, e.g. "02.12.2026, 07:15".
    private static string SyncTime(DateTimeOffset at) => at.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

    private async Task LoadAsync()
    {
        _loadError = null;
        var result = await Api.StatusAsync();
        _loading = false;
        if (!result.IsSuccess)
        {
            _loadError = result.Error;
            return;
        }

        _state = result.Value;
        Logger.CalendarLoaded(_state?.Status ?? CalendarStatusDto.NotConnected);
    }

    // "Erneut versuchen" disappears with the error; focus goes to the first control, or back to the button.
    private async Task ReloadAsync()
    {
        _loading = true;
        await LoadAsync();
        _focusId = _loadError is not null ? "cal-retry" : Connected ? DisconnectId : AppleIdId;
    }

    private async Task ConnectAsync()
    {
        if (_busy)
        {
            return;
        }

        _error?.Clear();
        _invalidField = string.IsNullOrWhiteSpace(_appleId) ? AppleIdId : string.IsNullOrWhiteSpace(_password) ? PasswordId : null;
        if (_invalidField is not null)
        {
            Logger.CalendarConnectIncomplete(_invalidField == AppleIdId ? "apple-id" : "password");
            _focusId = _invalidField;
            await ErrorAsync(L["ErrorRequired", _invalidField == AppleIdId ? L["CalAppleId"] : L["CalPassword"]].Value);
            return;
        }

        _busy = true;
        try
        {
            var result = await Api.ConnectAsync(new CalendarConnectRequestDto(_appleId.Trim(), _password.Trim()));
            _password = string.Empty;
            if (!result.IsSuccess)
            {
                _invalidField = result.Field switch
                {
                    CalendarApi.AppleIdField => AppleIdId,
                    CalendarApi.PasswordField => PasswordId,
                    _ => null,
                };
                Logger.CalendarConnectFailed(result.Field ?? "none");
                _focusId = _invalidField ?? AppleIdId;
                await ErrorAsync(result.Error!);
                return;
            }

            Logger.CalendarConnected();
            _appleId = string.Empty;
            await ShowAsync("CalConnectedNote", DisconnectId);
        }
        finally
        {
            _busy = false;
        }
    }

    private void AskDisconnect()
    {
        if (_busy)
        {
            return;
        }

        _error?.Clear();
        _password = string.Empty;
        _invalidField = null;
        _confirming = true;
    }

    private void CancelDisconnect()
    {
        // While the disconnect is under way, closing the question would hide a call that is still running.
        if (_busy)
        {
            return;
        }

        _confirming = false;
        _focusId = DisconnectId;
    }

    private async Task DisconnectAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        try
        {
            var result = await Api.DisconnectAsync();
            _confirming = false;
            if (!result.IsSuccess)
            {
                Logger.CalendarDisconnectFailed();
                _focusId = DisconnectId;
                await ErrorAsync(result.Error!);
                return;
            }

            Logger.CalendarDisconnected();
            _appleId = string.Empty;
            await ShowAsync("CalDisconnectedNote", AppleIdId);
        }
        finally
        {
            _busy = false;
        }
    }

    // The new state, its note said in the live region that stays, and the focus on the control that replaced the last one.
    private async Task ShowAsync(string noteKey, string focusId)
    {
        await LoadAsync();
        _focusId = _loadError is not null ? "cal-retry" : focusId;
        if (_status is not null)
        {
            await _status.Announce(L[noteKey].Value);
        }
    }

    private async Task ErrorAsync(string message)
    {
        if (_error is not null)
        {
            await _error.Announce(L["ErrorPrefix", message].Value);
        }
    }
}
