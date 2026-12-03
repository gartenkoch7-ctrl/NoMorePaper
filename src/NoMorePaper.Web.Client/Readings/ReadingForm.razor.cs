using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Accessibility;
using NoMorePaper.Web.Client.Classification;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Readings;

public sealed partial class ReadingForm
{
    /// <summary>The earliest day the server takes, so the form says "wrong day" before it asks.</summary>
    private static readonly DateOnly s_earliestDay = new(2000, 1, 1);

    private LiveRegion? _status;
    private LiveRegion? _error;
    private PendingFocus _focus = default!;
    private string _valueText = string.Empty;
    private DateOnly? _day;
    private (decimal Value, DateOnly Day) _sent;
    private ReadingSaveResultDto? _pending;
    private bool _valueInvalid;
    private bool _dayInvalid;
    private string? _valueError;
    private string? _dayError;
    private bool _busy;

    [Parameter, EditorRequired] public Guid ContractId { get; set; }

    [Parameter, EditorRequired] public UnitDto MeterUnit { get; set; }

    /// <summary>A value was stored (or kept); the page loads the list of measurements again.</summary>
    [Parameter] public EventCallback Saved { get; set; }

    [Inject] private IStringLocalizer<Strings> L { get; set; } = default!;

    [Inject] private ReadingsApi Api { get; set; } = default!;

    [Inject] private TimeProvider Clock { get; set; } = default!;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Inject] private ILogger<ReadingForm> Logger { get; set; } = default!;

    private string Unit => ReadingLabels.Unit(MeterUnit);

    private DateOnly Today => DateOnly.FromDateTime(Clock.GetLocalNow().DateTime);

    /// <summary>Puts a value from the meter photo into the field for the person to correct, and moves focus there.</summary>
    public void Prefill(decimal value)
    {
        _pending = null;
        _valueText = ReadingInput.Format(value, CultureInfo.CurrentCulture);
        _valueInvalid = false;
        _focus.On("read-value");
        StateHasChanged();
    }

    protected override void OnInitialized()
    {
        _focus = new PendingFocus(Js);
        _day = Today;
    }

    protected override Task OnAfterRenderAsync(bool firstRender) => _focus.ApplyAsync();

    private static string Day(DateOnly day) => day.ToString("d", CultureInfo.CurrentCulture);

    private void OnValueInput(ChangeEventArgs args)
    {
        _valueText = args.Value?.ToString() ?? string.Empty;
        if (_valueInvalid)
        {
            _valueInvalid = false;
            _error?.Clear();
        }
    }

    private void OnDayChanged()
    {
        if (_dayInvalid)
        {
            _dayInvalid = false;
            _error?.Clear();
        }
    }

    private async Task SaveAsync()
    {
        if (_busy)
        {
            return;
        }

        _valueInvalid = _dayInvalid = false;
        _valueError = _dayError = null;
        _error?.Clear();
        _status?.Clear();
        if (!ReadingInput.TryParse(_valueText, CultureInfo.CurrentCulture, out var value))
        {
            _valueInvalid = true;
            _valueError = L["ReadErrorValue"];
            Logger.ReadingNotSent("value");
            await ShowErrorAsync(L["ReadErrorValue"]);
            _focus.On("read-value");
            return;
        }

        if (_day is not { } day || day > Today || day < s_earliestDay)
        {
            _dayInvalid = true;
            _dayError = L["ReadErrorDay"];
            Logger.ReadingNotSent("day");
            await ShowErrorAsync(L["ReadErrorDay"]);
            _focus.On("read-day");
            return;
        }

        await SendAsync(value, day, confirmed: false);
    }

    private async Task SendAsync(decimal value, DateOnly day, bool confirmed)
    {
        _busy = true;
        _sent = (value, day);
        var result = await Api.SaveAsync(ContractId, new ReadingCreateDto(day, value, FromPhoto: false, ConfirmedUnusual: confirmed));
        _busy = false;
        if (!result.IsSuccess || result.Value is null)
        {
            Logger.ReadingsCallFailed("save");
            _valueInvalid = result.Field == ReadingsApi.ValueField;
            _dayInvalid = result.Field == ReadingsApi.DayField;
            var reason = result.Error ?? L["ErrorUnreachable"];
            _valueError = _valueInvalid ? reason : null;
            _dayError = _dayInvalid ? reason : null;
            await ShowErrorAsync(L["ErrorPrefix", reason]);
            _focus.On(_dayInvalid ? "read-day" : "read-value");
            return;
        }

        if (result.Value.Outcome == ReadingSaveOutcomeDto.NeedsConfirmation)
        {
            _pending = result.Value;
            Logger.ReadingNeedsConfirmation(result.Value.Warning);
            _focus.On("read-odd-heading");
            return;
        }

        Logger.ReadingSaved("manual", result.Value.Outcome);
        _pending = null;
        _valueText = string.Empty;
        if (_status is not null)
        {
            await _status.Announce(SavedText(result.Value));
        }

        _focus.On("read-value");
        await Saved.InvokeAsync();
    }

    private Task ConfirmAsync() => _busy ? Task.CompletedTask : SendAsync(_sent.Value, _sent.Day, confirmed: true);

    private void CancelPending()
    {
        _pending = null;
        _focus.On("read-value");
    }

    private void Reset()
    {
        if (_busy)
        {
            return;
        }

        _error?.Clear();
        _status?.Clear();
        _valueText = string.Empty;
        _day = Today;
        _valueInvalid = false;
        _dayInvalid = false;
        _focus.On("read-value");
    }

    private string SavedText(ReadingSaveResultDto result)
    {
        var (value, day) = _sent;
        var text = result.Outcome switch
        {
            ReadingSaveOutcomeDto.Replaced => L["ReadSavedReplaced", ReadingInput.Format(value, CultureInfo.CurrentCulture), Unit, Day(day)].Value,
            ReadingSaveOutcomeDto.Kept => L["ReadSavedKept", Day(day)].Value,
            _ => L["ReadSavedAdded", ReadingInput.Format(value, CultureInfo.CurrentCulture), Unit, Day(day)].Value,
        };
        return result.Conflict ? $"{text} {L["ReadSavedConflict"]}" : text;
    }

    private string WarningText(ReadingSaveResultDto pending)
    {
        var reference = pending.ReferenceValue is { } number ? ReadingInput.Format(number, CultureInfo.CurrentCulture) : string.Empty;
        var day = pending.ReferenceDay is { } at ? Day(at) : string.Empty;
        return L[ReadingLabels.WarningKey(pending.Warning), day, reference, Unit];
    }

    private async Task ShowErrorAsync(string message)
    {
        if (_error is not null)
        {
            await _error.Announce(message);
        }
    }
}
