using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Web.Client.Accessibility;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Deadlines;

/// <summary>
/// "Fristarten" of the deadline settings (Stitch 18): loads the setting per kind, checks the lead days (0–90)
/// before anything is sent and saves all kinds with one call.
/// </summary>
public sealed partial class DeadlineKindsSection
{
    private const int MaxLeadDays = 90;

    private List<KindRow> _rows = [];
    private LiveRegion? _status;
    private LiveRegion? _error;
    private string? _loadError;
    private string? _focusId;
    private int _changes;
    private bool _loading = true;
    private bool _busy;
    private bool _saved;

    [Inject] private IStringLocalizer<Strings> L { get; set; } = default!;

    [Inject] private DeadlinesApi Api { get; set; } = default!;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Inject] private ILogger<DeadlineKindsSection> Logger { get; set; } = default!;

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

    private static string FieldId(DeadlineKindDto kind, string field) => $"dl-kind-{kind.ToString().ToLowerInvariant()}-{field}";

    private static int Lead(KindRow row) => TryLead(row.Lead, out var days) ? days : 0;

    private static bool TryLead(string text, out int days) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out days) && days <= MaxLeadDays;

    private async Task LoadAsync()
    {
        _loadError = null;
        var result = await Api.KindSettingsAsync();
        _loading = false;
        if (!result.IsSuccess)
        {
            _loadError = result.Error;
            return;
        }

        _rows = [.. (result.Value ?? []).OrderBy(setting => setting.Kind)
            .Select(setting => new KindRow(setting.Kind, setting.LeadDays.ToString(CultureInfo.InvariantCulture)) { Adoption = setting.Adoption })];
        Logger.DeadlineKindsLoaded(_rows.Count);
    }

    // "Erneut versuchen" disappears with the error; focus goes to the first field, or back to it.
    private async Task ReloadAsync()
    {
        _loading = true;
        await LoadAsync();
        _focusId = _loadError is not null ? "dl-kinds-retry" : _rows.Count > 0 ? FieldId(_rows[0].Kind, "adoption") : null;
    }

    private void AdoptionChanged(KindRow row, ChangeEventArgs e)
    {
        if (Enum.TryParse<DeadlineAdoptionDto>(e.Value?.ToString(), out var adoption))
        {
            row.Adoption = adoption;
        }

        Changed();
    }

    // The "ungültig" message goes once no field is marked any more; it must not outlive its cause.
    private void LeadChanged(KindRow row, ChangeEventArgs e)
    {
        row.Lead = e.Value?.ToString() ?? string.Empty;
        if (row.Invalid)
        {
            row.Invalid = false;
            if (!_rows.Any(other => other.Invalid))
            {
                _error?.Clear();
            }
        }

        Changed();
    }

    // "Gespeichert" only stays while nothing was changed since; the count also catches a change during the call.
    private void Changed()
    {
        _changes++;
        if (_saved)
        {
            _saved = false;
            _status?.Clear();
        }
    }

    private async Task SaveAsync()
    {
        if (_busy)
        {
            return;
        }

        _error?.Clear();
        Changed();
        foreach (var row in _rows)
        {
            row.Invalid = !TryLead(row.Lead, out _);
        }

        if (_rows.FirstOrDefault(row => row.Invalid) is { } invalid)
        {
            Logger.DeadlineKindsSaveFailed("invalid-lead");
            _focusId = FieldId(invalid.Kind, "lead");
            await ErrorAsync(L["ClsErrorInvalid"].Value);
            return;
        }

        _busy = true;
        try
        {
            var settings = _rows.Select(row => new DeadlineKindSettingDto(row.Kind, row.Adoption, Lead(row))).ToList();
            var changes = _changes;
            var result = await Api.SaveKindSettingsAsync(settings);
            if (!result.IsSuccess)
            {
                Logger.DeadlineKindsSaveFailed("refused");
                await ErrorAsync(result.Error!);
                return;
            }

            var automatic = settings.Count(setting => setting.Adoption == DeadlineAdoptionDto.Automatic);
            var never = settings.Count(setting => setting.Adoption == DeadlineAdoptionDto.Never);
            Logger.DeadlineKindsSaved(automatic, never);
            _saved = _changes == changes;
            if (_saved && _status is not null)
            {
                await _status.Announce(L["DlKindsSaved"].Value);
            }
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task ErrorAsync(string message)
    {
        if (_error is not null)
        {
            await _error.Announce(L["ErrorPrefix", message].Value);
        }
    }

    private sealed class KindRow(DeadlineKindDto kind, string lead)
    {
        public DeadlineKindDto Kind { get; } = kind;

        public DeadlineAdoptionDto Adoption { get; set; }

        /// <summary>
        /// The loaded value, rendered into the field. It never changes while typing: rendering what was typed would
        /// write back "" for an unfinished number such as "-" and wipe it under the cursor.
        /// </summary>
        public string Initial { get; } = lead;

        public string Lead { get; set; } = lead;

        public bool Invalid { get; set; }
    }
}
