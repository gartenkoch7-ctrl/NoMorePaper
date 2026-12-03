using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using NoMorePaper.Web.Client.Accessibility;
using NoMorePaper.Web.Client.Classification;
using NoMorePaper.Web.Client.Deadlines;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Pages;

/// <summary>
/// <c>/fristen</c>: the deadlines of every document the account sees, in groups. Confirming, dismissing,
/// checking off, reopening and changing happen in the entry. After each action the list is loaded again, the
/// result is said, and focus goes to the same place of the list (<see cref="DeadlineFocus"/>).
/// </summary>
public sealed partial class Deadlines
{
    private PendingFocus _focus = default!;
    private LiveRegion? _status;
    private LiveRegion? _error;
    private DeadlineGroups _groups = DeadlineGroups.Empty;
    private DateOnly _today;

    // Several forms may be open at once; an action on another entry must not throw away what was typed.
    private readonly HashSet<Guid> _editing = [];
    private Guid? _asking;
    private string? _loadError;
    private bool _loading = true;
    private bool _showDone;
    private bool _busy;

    [Inject] private IStringLocalizer<Strings> L { get; set; } = default!;

    [Inject] private DeadlinesApi Api { get; set; } = default!;

    [Inject] private TimeProvider Clock { get; set; } = default!;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Inject] private ILogger<Deadlines> Logger { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        _focus = new PendingFocus(Js);
        await LoadAsync();
    }

    protected override Task OnAfterRenderAsync(bool firstRender) => _focus.ApplyAsync();

    private static string GroupKey(DeadlineGroup group) => group switch
    {
        DeadlineGroup.New => "DlGroupNew",
        DeadlineGroup.Overdue => "DlGroupOverdue",
        DeadlineGroup.Week => "DlGroupWeek",
        DeadlineGroup.Later => "DlGroupLater",
        _ => "DlGroupDone",
    };

    // The done ones come with the list, so "Erledigte zeigen (n)" knows n and opens without a call.
    private async Task LoadAsync()
    {
        _loadError = null;
        var result = await Api.ListAsync(includeDone: true);
        _loading = false;
        if (!result.IsSuccess)
        {
            // The list is not shown, so neither are its forms; after "Erneut versuchen" they would reopen stale.
            _loadError = result.Error;
            _editing.Clear();
            _asking = null;
            return;
        }

        _today = DateOnly.FromDateTime(Clock.GetLocalNow().DateTime);
        _groups = DeadlineGroups.From(result.Value ?? [], _today);

        // The switch disappears with the last done one; the next done one must not appear already open.
        _showDone &= _groups.Done.Count > 0;
        var open = _groups.New.Count + _groups.Overdue.Count + _groups.OpenCount(_today);
        Logger.DeadlinesLoaded(open, _groups.Done.Count);
    }

    // "Erneut versuchen" disappears with the error, so focus must not stay on it. A note of the action before the
    // failed load belongs to the old list.
    private async Task ReloadAsync()
    {
        _status?.Clear();
        _error?.Clear();
        _loading = true;
        await LoadAsync();
        _focus.On(_loadError is null ? DeadlineFocus.Heading : DeadlineFocus.Retry);
    }

    // Not while a call runs: the place to put focus afterwards is worked out with the list as it was shown.
    private void ToggleDone()
    {
        if (_busy)
        {
            return;
        }

        _showDone = !_showDone;
        Logger.DeadlinesDoneShown(_showDone);
    }

    // A failed reload says so itself (DlLoadError); a second message would only repeat or contradict it.
    private async Task ErrorAsync(string? message)
    {
        if (_error is not null && message is not null)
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
