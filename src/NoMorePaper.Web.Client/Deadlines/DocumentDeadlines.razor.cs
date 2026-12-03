using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Web.Client.Accessibility;
using NoMorePaper.Web.Client.Classification;
using NoMorePaper.Web.Client.Documents;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Deadlines;

/// <summary>
/// The deadlines of one document in the viewer. Open ones first, then the checked-off ones, each by date;
/// dismissed ones are not shown. Every call reloads the list, says the result and puts focus next to where it was.
/// </summary>
public sealed partial class DocumentDeadlines
{
    private const string Heading = "dl-doc-heading";
    private const string Retry = "dl-doc-retry";
    private const string AddButton = "dl-doc-add";

    private PendingFocus _focus = default!;
    private LiveRegion? _status;
    private string? _actionError;
    private IReadOnlyList<DeadlineDto> _items = [];
    private DateOnly _today;
    private Guid? _editing;
    private Guid? _asking;
    private string? _loadError;
    private bool _loading = true;
    private bool _adding;
    private bool _busy;

    [Parameter, EditorRequired] public Guid DocumentId { get; set; }

    /// <summary>The account may edit the document, so it may add a deadline by hand.</summary>
    [Parameter] public bool CanAdd { get; set; }

    [Inject] private IStringLocalizer<Strings> L { get; set; } = default!;

    [Inject] private DeadlinesApi Api { get; set; } = default!;

    [Inject] private TimeProvider Clock { get; set; } = default!;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Inject] private ILogger<DocumentDeadlines> Logger { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        _focus = new PendingFocus(Js);
        await LoadAsync();
    }

    protected override Task OnAfterRenderAsync(bool firstRender) => _focus.ApplyAsync();

    private async Task LoadAsync()
    {
        _loadError = null;
        var result = await Api.ForDocumentAsync(DocumentId);
        _loading = false;
        if (!result.IsSuccess)
        {
            _loadError = result.Error;
            _editing = null;
            _asking = null;
            _adding = false;
            (_similar, _pendingAdd) = (null, null);
            Logger.DocumentDeadlinesLoadFailed();
            return;
        }

        _today = DateOnly.FromDateTime(Clock.GetLocalNow().DateTime);
        _items = [.. (result.Value ?? [])
            .Where(deadline => deadline.State != DeadlineStateDto.Dismissed)
            .OrderBy(deadline => deadline.State == DeadlineStateDto.Done)
            .ThenBy(deadline => deadline.DueDate)
            .ThenBy(deadline => deadline.DueTime ?? TimeOnly.MinValue)];
        if (_similar is { } asked && _items.All(item => item.Id != asked.Id))
        {
            // The recognized deadline it asked about is gone (confirmed elsewhere, dismissed): nothing to ask any more.
            (_similar, _pendingAdd) = (null, null);
        }

        Logger.DocumentDeadlinesLoaded(_items.Count);
    }

    private async Task ReloadAsync()
    {
        _status?.Clear();
        _actionError = null;
        _loading = true;
        await LoadAsync();
        _focus.On(_loadError is null ? Heading : Retry);
    }

    private void OpenAdd()
    {
        if (!_busy)
        {
            _adding = true;
        }
    }

    private void CancelAdd()
    {
        _adding = false;
        (_similar, _pendingAdd) = (null, null);
        _focus.On(AddButton);
    }
}
