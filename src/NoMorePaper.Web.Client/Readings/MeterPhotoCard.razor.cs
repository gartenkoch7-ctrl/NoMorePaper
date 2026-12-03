using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Web.Client.Accessibility;
using NoMorePaper.Web.Client.Classification;
using NoMorePaper.Web.Client.Documents;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Readings;

public sealed partial class MeterPhotoCard
{
    /// <summary>The OCR of the Worker takes a few seconds; the card asks every two seconds for about a minute and a half.</summary>
    private const int MaxChecks = 45;

    private static readonly TimeSpan s_checkEvery = TimeSpan.FromSeconds(2);

    private readonly CancellationTokenSource _leave = new();
    private LiveRegion? _status;
    private LiveRegion? _error;
    private PendingFocus _focus = default!;
    private PhotoState _state;
    private Guid _documentId;
    private decimal _value;
    private ReadingSaveResultDto? _pending;
    private int _inputKey;
    private bool _busy;

    private enum PhotoState
    {
        Idle,
        Reading,
        Found,
    }

    [Parameter, EditorRequired] public Guid ContractId { get; set; }

    [Parameter, EditorRequired] public UnitDto MeterUnit { get; set; }

    /// <summary>The proposal was confirmed and stored; the page loads the list of measurements again.</summary>
    [Parameter] public EventCallback Saved { get; set; }

    /// <summary>"Korrigieren": the proposed value goes to the hand form.</summary>
    [Parameter] public EventCallback<decimal> Correct { get; set; }

    [Inject] private IStringLocalizer<Strings> L { get; set; } = default!;

    [Inject] private DocumentApi Uploads { get; set; } = default!;

    [Inject] private ReadingsApi Api { get; set; } = default!;

    [Inject] private TimeProvider Clock { get; set; } = default!;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Inject] private ILogger<MeterPhotoCard> Logger { get; set; } = default!;

    private string Unit => ReadingLabels.Unit(MeterUnit);

    private DateOnly Today => DateOnly.FromDateTime(Clock.GetLocalNow().DateTime);

    public void Dispose()
    {
        _leave.Cancel();
        _leave.Dispose();
    }

    protected override void OnInitialized() => _focus = new PendingFocus(Js);

    protected override Task OnAfterRenderAsync(bool firstRender) => _focus.ApplyAsync();

    private async Task OnPhotoAsync(InputFileChangeEventArgs args)
    {
        if (_state == PhotoState.Reading)
        {
            // One photo at a time: a second loop would share the state of the first.
            _inputKey++;
            await ShowErrorAsync(L["ReadPhotoBusy"]);
            return;
        }

        _error?.Clear();
        _status?.Clear();
        _pending = null;
        _state = PhotoState.Idle;
        var file = args.File;
        if (!file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            await ShowErrorAsync(L["ReadPhotoNotImage"]);
            return;
        }

        _state = PhotoState.Reading;
        await AnnounceAsync(L["ReadPhotoReading"]);
        try
        {
            var upload = await Uploads.UploadAsync(file, ct: _leave.Token);
            var id = upload.Value?.Id ?? upload.ExistingId;
            if (id is not { } documentId)
            {
                _state = PhotoState.Idle;
                Logger.ReadingsCallFailed("photo-upload");
                await ShowErrorAsync(L["ErrorPrefix", upload.Error ?? L["ErrorUnreachable"]]);
                return;
            }

            Logger.MeterPhotoUploaded();
            _documentId = documentId;
            await PollAsync();
        }
        catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException)
        {
            // The page was left.
        }
    }

    private async Task PollAsync()
    {
        for (var check = 1; check <= MaxChecks; check++)
        {
            var result = await Api.PhotoProposalAsync(ContractId, _documentId, _leave.Token);
            if (!result.IsSuccess || result.Value is null)
            {
                _state = PhotoState.Idle;
                Logger.ReadingsCallFailed("photo-proposal");
                await ShowErrorAsync(L["ErrorPrefix", result.Error ?? L["ErrorUnreachable"]]);
                return;
            }

            switch (result.Value)
            {
                case { Status: MeterPhotoStatusDto.Found, Value: { } found }:
                    _value = found;
                    _state = PhotoState.Found;
                    Logger.MeterPhotoProposed(MeterPhotoStatusDto.Found, check);
                    await AnnounceAsync(L["ReadProposalText", ReadingInput.Format(found, CultureInfo.CurrentCulture), Unit]);
                    _focus.On("read-proposal-heading");
                    return;
                case { Status: MeterPhotoStatusDto.NotFound }:
                    _state = PhotoState.Idle;
                    Logger.MeterPhotoProposed(MeterPhotoStatusDto.NotFound, check);
                    await ShowErrorAsync(L["ReadPhotoNotFound"]);
                    return;
            }

            await Task.Delay(s_checkEvery, _leave.Token);
        }

        _state = PhotoState.Idle;
        Logger.MeterPhotoGaveUp(MaxChecks);
        await ShowErrorAsync(L["ReadPhotoTimeout"]);
    }

    private Task SaveProposalAsync() => _busy ? Task.CompletedTask : SendAsync(confirmed: false);

    private Task ConfirmAnywayAsync() => _busy ? Task.CompletedTask : SendAsync(confirmed: true);

    private async Task SendAsync(bool confirmed)
    {
        _busy = true;
        _error?.Clear();
        var result = await Api.SaveAsync(
            ContractId, new ReadingCreateDto(Today, _value, FromPhoto: true, DocumentId: _documentId, ConfirmedUnusual: confirmed));
        _busy = false;
        if (!result.IsSuccess || result.Value is null)
        {
            Logger.ReadingsCallFailed("photo-save");
            await ShowErrorAsync(L["ErrorPrefix", result.Error ?? L["ErrorUnreachable"]]);
            _focus.On("read-proposal-save");
            return;
        }

        if (result.Value.Outcome == ReadingSaveOutcomeDto.NeedsConfirmation)
        {
            _pending = result.Value;
            Logger.ReadingNeedsConfirmation(result.Value.Warning);
            _focus.On("read-photo-odd-heading");
            return;
        }

        Logger.ReadingSaved("photo", result.Value.Outcome);
        _pending = null;
        _state = PhotoState.Idle;
        _inputKey++;
        var saved = result.Value.Outcome == ReadingSaveOutcomeDto.Kept
            ? L["ReadSavedKept", Today.ToString("d", CultureInfo.CurrentCulture)].Value
            : L[result.Value.Outcome == ReadingSaveOutcomeDto.Replaced ? "ReadSavedReplaced" : "ReadSavedAdded", ReadingInput.Format(_value, CultureInfo.CurrentCulture), Unit, Today.ToString("d", CultureInfo.CurrentCulture)].Value;
        await AnnounceAsync(result.Value.Conflict ? $"{saved} {L["ReadSavedConflict"]}" : saved);
        _focus.On("read-photo");
        await Saved.InvokeAsync();
    }

    private async Task CorrectAsync()
    {
        Logger.MeterPhotoCorrect();
        _state = PhotoState.Idle;
        _inputKey++;
        await Correct.InvokeAsync(_value);
    }

    private void CancelPending()
    {
        _pending = null;
        _focus.On("read-proposal-save");
    }

    private string WarningText(ReadingSaveResultDto pending)
    {
        var reference = pending.ReferenceValue is { } number ? ReadingInput.Format(number, CultureInfo.CurrentCulture) : string.Empty;
        var day = pending.ReferenceDay is { } at ? at.ToString("d", CultureInfo.CurrentCulture) : string.Empty;
        return L[ReadingLabels.WarningKey(pending.Warning), day, reference, Unit];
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
