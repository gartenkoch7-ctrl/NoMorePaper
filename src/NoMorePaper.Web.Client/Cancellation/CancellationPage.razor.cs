using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using NoMorePaper.Contracts.Cancellation;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Web.Client.Accessibility;
using NoMorePaper.Web.Client.Classification;
using NoMorePaper.Web.Client.Contracts;
using NoMorePaper.Web.Client.Design;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.Web.Client.Cancellation;

/// <summary>
/// <c>/vertraege/{id}/kuendigung</c>: choose the kind of letter, check the sender, read the letter and make it as PDF on
/// the contract. The letter text always comes from the server (the template and its rules live there); the page asks for it
/// again when the kind or a sender value changes. Making the PDF is refused on the page while a mandatory value is
/// missing, saying which; focus then goes to that field.
/// </summary>
public sealed partial class CancellationPage
{
    internal const string Heading = "kd-heading";

    internal const string Retry = "kd-retry";

    internal const string DoneHeading = "kd-done-heading";

    private static readonly (CancellationKindDto Kind, string Suffix, string Label)[] Options =
    [
        (CancellationKindDto.Ordinary, "ordinary", "KdKindOrdinary"),
        (CancellationKindDto.PriceIncrease, "price", "KdKindPrice"),
        (CancellationKindDto.Relocation, "move", "KdKindMove"),
    ];

    private readonly SenderForm _sender = new();
    private PendingFocus _focus = default!;
    private LiveRegion? _status;
    private LiveRegion? _error;
    private ContractDetailDto? _detail;
    private IReadOnlyList<BreadcrumbItem> _path = [];
    private CancellationPreviewDto? _preview;
    private IReadOnlyList<LetterFieldDto> _missing = [];
    private CancellationKindDto _kind = CancellationKindDto.Ordinary;
    private int _previewVersion;
    private bool _creating;
    private string? _loadError;
    private string? _previewError;
    private bool _loading = true;
    private bool _busy;
    private Guid? _createdId;

    [Parameter] public Guid Id { get; set; }

    [Inject] private IStringLocalizer<Strings> L { get; set; } = default!;

    [Inject] private ContractsApi ContractApi { get; set; } = default!;

    [Inject] private CancellationApi Api { get; set; } = default!;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Inject] private ILogger<CancellationPage> Logger { get; set; } = default!;

    private ContractDto? ThisContract => _detail?.Contract;

    private string Subtitle => ThisContract is null
        ? string.Empty
        : ThisContract.ContractNumber is { } number
            ? L["KdSubtitle", ThisContract.Provider, number]
            : ThisContract.Provider;

    protected override async Task OnParametersSetAsync()
    {
        _focus ??= new PendingFocus(Js);
        _loading = true;
        _createdId = null;
        // A new contract must not inherit the previous one's customer number or kind.
        _sender.CustomerNumber = string.Empty;
        _kind = CancellationKindDto.Ordinary;
        _preview = null;
        _missing = [];
        await LoadAsync();
        _focus.On(_loadError is null ? Heading : Retry);
    }

    protected override Task OnAfterRenderAsync(bool firstRender) => _focus.ApplyAsync();

    private async Task LoadAsync()
    {
        _loadError = null;
        var contract = await ContractApi.GetAsync(Id);
        var addresses = contract.IsSuccess ? await Api.GetAddressesAsync() : null;
        if (!contract.IsSuccess || addresses is not { IsSuccess: true })
        {
            _loading = false;
            _loadError = contract.Error ?? addresses?.Error;
            return;
        }

        _detail = contract.Value!;
        _path =
        [
            new BreadcrumbItem(L["CtTitle"], ContractLinks.List),
            new BreadcrumbItem(_detail.Contract.Provider, ContractLinks.Of(Id)),
            new BreadcrumbItem(L["KdTitle"], null),
        ];
        var sender = addresses.Value!.Sender;
        _sender.Name = sender?.Name ?? string.Empty;
        _sender.Street = sender?.Street ?? string.Empty;
        _sender.PostalCode = sender?.PostalCode ?? string.Empty;
        _sender.City = sender?.City ?? string.Empty;
        Logger.CancellationPageLoaded(sender is not null);
        await PreviewAsync();
        _loading = false;
    }

    private async Task ReloadAsync()
    {
        _status?.Clear();
        _error?.Clear();
        _loading = true;
        await LoadAsync();
        _focus.On(_loadError is null ? Heading : Retry);
    }

    // Arrow keys on the radios start several previews in a row; only the newest answer may be shown, or the text read out
    // would not match the kind that is chosen. Returns false when a newer preview took over meanwhile.
    private async Task<bool> PreviewAsync()
    {
        var version = ++_previewVersion;
        var result = await Api.PreviewAsync(Id, _sender.ToRequest(_kind));
        if (version != _previewVersion)
        {
            return false;
        }

        _previewError = result.Error;
        if (!result.IsSuccess)
        {
            Logger.CancellationFailed("preview");
            return true;
        }

        _preview = result.Value!;
        _missing = _preview.Missing;
        Logger.CancellationPreviewed(_kind, _missing.Count);
        return true;
    }

    private async Task ChooseAsync(CancellationKindDto kind)
    {
        _kind = kind;
        _createdId = null;
        await PreviewAsync();
    }

    private async Task RefreshAsync()
    {
        _createdId = null;
        await PreviewAsync();
    }

    private async Task CreateAsync()
    {
        // A second click while the previews run must not start a second run: the two would keep making each other stale.
        if (_busy || _creating)
        {
            return;
        }

        _creating = true;
        try
        {
            await CreateCoreAsync();
        }
        finally
        {
            _creating = false;
        }
    }

    private async Task CreateCoreAsync()
    {
        if (_busy)
        {
            return;
        }

        _error?.Clear();
        _status?.Clear();
        // Fields commit on change, so a click on the button can overtake the preview request: ask again with the final values.
        // If the user changed something while this ran, ask again until the preview matches what is on the page
        // (bounded, so an endless stream of changes cannot hold the click for ever).
        var current = false;
        for (var attempt = 0; attempt < 5 && !current; attempt++)
        {
            current = await PreviewAsync();
        }

        if (!current)
        {
            await _error!.Announce(L["KdChangedMeanwhile"]);
            return;
        }

        if (_previewError is not null)
        {
            await _error!.Announce(_previewError);
            return;
        }

        if (SenderForm.FirstMissing(_missing) is { } first)
        {
            // Said and focused, not just disabled: a disabled button would leave the user without a hint why.
            Logger.CancellationBlocked(_missing.Count);
            var names = string.Join(", ", _missing.Order().Select(field => L[SenderForm.LabelKey(field)].Value));
            await _error!.Announce(L["KdBlocked", names]);
            await Js.InvokeVoidAsync("nmpForms.focusById", SenderForm.FieldId("kd", first));
            return;
        }

        _busy = true;
        var result = await Api.CreateAsync(Id, _sender.ToRequest(_kind));
        _busy = false;
        if (!result.IsSuccess)
        {
            Logger.CancellationFailed("create");
            await _error!.Announce(result.Error!);
            return;
        }

        _createdId = result.Value!.DocumentId;
        Logger.CancellationCreated(_kind);
        await _status!.Announce(L["KdCreatedAnnounce"]);
        _focus.On(DoneHeading);
    }

    private string KindHint(CancellationKindDto kind) => kind switch
    {
        CancellationKindDto.Ordinary => ThisContract?.NextCancellation is { } window
            ? L["KdOrdinaryHint", Date(window.EndsOn), Date(window.LastDay)]
            : L["KdOrdinaryUnknown"],
        // The letter names the newest notice (also a hidden or old one); the contract page's alert only covers a recent, visible one.
        CancellationKindDto.PriceIncrease => (_preview?.PriceNoticeFrom ?? _detail?.PriceAlert?.EffectiveFrom) is { } since
            ? L["KdPriceHint", Date(since)]
            : L["KdPriceUnknown"],
        _ => L["KdMoveHint"],
    };

    private static string Date(DateOnly date) => date.ToString("d", CultureInfo.CurrentCulture);
}
