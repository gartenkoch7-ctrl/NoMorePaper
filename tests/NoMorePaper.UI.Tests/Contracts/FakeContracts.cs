using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Contracts.Documents;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.UI.Tests.Contracts;

/// <summary>
/// An in-browser stand-in for the contracts API: it keeps the contracts, answers the calls of the three contract pages and
/// applies them, so the page's reload after each action sees what the server would answer. The browser's clock stands
/// still on <see cref="Today"/> (noon, local time).
/// </summary>
internal sealed class FakeContracts(params ContractDetailDto[] contracts)
{
    public static readonly DateOnly Today = new(2026, 12, 14);

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    private readonly List<ContractDetailDto> _items = [.. contracts];

    /// <summary>The calls that change something, as "METHOD path" (ids as written in the URL).</summary>
    public List<string> Calls { get; } = [];

    /// <summary>The bodies of the calls that send one, in order.</summary>
    public List<string> Bodies { get; } = [];

    /// <summary>Answer of every call that changes something (204 applies it, 409: changed meanwhile).</summary>
    public int ActionStatus { get; set; } = 204;

    /// <summary>Answer of the list call and the read; anything but 200 shows the load error.</summary>
    public int ReadStatus { get; set; } = 200;

    public IReadOnlyList<ContractDetailDto> Items => _items;

    /// <summary>A contract that another member decided or deleted meanwhile.</summary>
    public void Remove(Guid id) => _items.RemoveAll(item => item.Contract.Id == id);

    /// <summary>A contract that another member ended meanwhile.</summary>
    public void MarkEnded(Guid id)
    {
        var index = _items.FindIndex(item => item.Contract.Id == id);
        _items[index] = _items[index] with { Contract = _items[index].Contract with { State = ContractStateDto.Ended, EndedOn = Today } };
    }

    /// <summary>Gives a contract a price notice, as the server does for an announced rise.</summary>
    public void SetPriceAlert(Guid id, PriceAlertDto alert)
    {
        var index = _items.FindIndex(item => item.Contract.Id == id);
        _items[index] = _items[index] with { PriceAlert = alert };
    }

    /// <summary>Documents the picker offers.</summary>
    public List<DocumentSummaryDto> Candidates { get; } = [];

    public static ContractDto Contract(
        string provider, CommodityDto commodity = CommodityDto.Electricity, ContractStateDto state = ContractStateDto.Active, string? number = null,
        bool canEdit = true, ContractTermDto? term = null, NoticePeriodDto? notice = null, CancellationWindowDto? next = null, DateOnly? endedOn = null) =>
        new(Guid.NewGuid(), commodity, provider, number, state, false, canEdit, term, notice, new MoneyDto(85.5m, "EUR"), null, endedOn, next,
            state == ContractStateDto.Suggested ? null : new MeterDto(Guid.NewGuid(), commodity == CommodityDto.Gas ? UnitDto.CubicMetre : UnitDto.KilowattHour, null, null));

    public static ContractDetailDto Detail(
        ContractDto contract, TariffDto? tariff = null, IReadOnlyList<ContractDocumentDto>? documents = null, IReadOnlyList<ContractYearDto>? years = null) =>
        new(contract, tariff, documents ?? [], years ?? [], null, null);

    public static TariffDto Tariff() =>
        new(Guid.NewGuid(), new DateOnly(2026, 1, 1), null, UnitDto.KilowattHour, new PriceComponentDto(0.312m, PriceBasisDto.PerUnit),
            new PriceComponentDto(14.5m, PriceBasisDto.PerMonth), "EUR", true, null, null, false, null);

    /// <summary>A suggestion, two active contracts (one with prices and a cancellation date) and an ended one.</summary>
    public static FakeContracts Sample() => new(
        Detail(Contract("Stadtwerke Nord", state: ContractStateDto.Suggested, number: "ST-4711")),
        Detail(
            Contract(
                "Vattenfall", number: "V-100", term: new ContractTermDto(new DateOnly(2025, 1, 1), 12, 12), notice: new NoticePeriodDto(6, NoticeUnitDto.Weeks),
                next: new CancellationWindowDto(new DateOnly(2027, 11, 19), new DateOnly(2027, 12, 31))),
            Tariff(),
            [new ContractDocumentDto(Guid.NewGuid(), "Vertrag Vattenfall", new DateTimeOffset(2026, 3, 1, 10, 0, 0, TimeSpan.Zero), false)],
            [new ContractYearDto(2025, 3650m, new MoneyDto(1200m, "EUR"), false), new ContractYearDto(2026, null, new MoneyDto(1300m, "EUR"), true)]),
        Detail(Contract("Erdgas Süd", CommodityDto.Gas, number: "G-7")),
        Detail(Contract("Wasserwerk Alt", CommodityDto.Water, ContractStateDto.Ended, endedOn: new DateOnly(2025, 6, 30))));

    public async Task<BrowserSession> OpenAsync(ServerFixture server, string culture = SupportedCultures.German, string path = "/vertraege", int? width = null)
    {
        var accounts = new FakeAccounts();
        return await server.OpenAsync(path, culture, signedIn: true, prepare: async page =>
        {
            if (width is { } w)
            {
                await page.SetViewportSizeAsync(w, 900);
            }

            await page.Clock.SetFixedTimeAsync(Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + "T12:00:00");
            await accounts.InstallAsync(page, signedIn: true);
            await InstallAsync(page);
        });
    }

    public async Task InstallAsync(IPage page)
    {
        await page.RouteAsync(new Regex(@"/api/documents\?page=1&pageSize=50"), route => JsonAsync(route, 200, Candidates));
        await page.RouteAsync(new Regex(@"/api/contracts(/[0-9a-f-]{36}(/[a-z-]+(/[0-9a-f-]{36})?)?)?$"), HandleAsync);
    }

    private Task HandleAsync(IRoute route)
    {
        var request = route.Request;
        var parts = new Uri(request.Url).AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Skip(2).ToArray();
        var id = parts.Length > 0 ? Guid.Parse(parts[0]) : (Guid?)null;
        var action = parts.Length > 1 ? parts[1] : string.Empty;
        if (request.Method == "GET")
        {
            // The notes of track G come from their own fake; here a contract simply has none.
            if (action == "alerts")
            {
                return JsonAsync(route, 200, Array.Empty<object>());
            }

            return ReadStatus != 200 ? JsonAsync(route, ReadStatus, new { }) : id is null ? JsonAsync(route, 200, List()) : JsonAsync(route, 200, _items.First(item => item.Contract.Id == id));
        }

        Calls.Add($"{request.Method} {new Uri(request.Url).AbsolutePath}");
        if (request.PostData is { } body)
        {
            Bodies.Add(body);
        }

        if (request.Method == "POST" && id is null)
        {
            return CreateAsync(route, request.PostData!);
        }

        if (ActionStatus != 204)
        {
            return JsonAsync(route, ActionStatus, new { });
        }

        if (action == "cancellation-deadline")
        {
            return DeadlineAsync(route, id!.Value);
        }

        Apply(id!.Value, request.Method, action, parts.Length > 2 ? Guid.Parse(parts[2]) : null, request.PostData);
        return route.FulfillAsync(new RouteFulfillOptions { Status = 204 });
    }

    private ContractListDto List() => new(
        [.. _items.Select(item => new ContractSummaryDto(item.Contract, item.CurrentTariff))],
        [
            new ContractCostDto(CommodityDto.Electricity, 2025, new MoneyDto(1200m, "EUR"), false),
            new ContractCostDto(CommodityDto.Electricity, 2026, new MoneyDto(1300m, "EUR"), true),
            new ContractCostDto(CommodityDto.Gas, 2026, new MoneyDto(900m, "EUR"), false),
        ]);

    private Task CreateAsync(IRoute route, string body)
    {
        if (ActionStatus != 204)
        {
            return JsonAsync(route, ActionStatus, new { });
        }

        var save = JsonSerializer.Deserialize<ContractSaveDto>(body, _json)!;
        var created = Detail(Contract(save.Provider, save.Commodity, number: save.ContractNumber, term: save.Term, notice: save.Notice));
        _items.Add(created);
        return JsonAsync(route, 201, created);
    }

    private Task DeadlineAsync(IRoute route, Guid id)
    {
        var index = _items.FindIndex(item => item.Contract.Id == id);
        var window = _items[index].Contract.NextCancellation!;
        var deadline = new DeadlineDto(
            Guid.NewGuid(), Guid.NewGuid(), "Vertrag", DeadlineKindDto.Cancellation, window.LastDay, null, "Vattenfall", null, DeadlineStateDto.Open,
            Automatic: false, Past: false, CanEdit: true, InCalendar: false, null);
        _items[index] = _items[index] with { CancellationDeadlineId = deadline.Id };
        return JsonAsync(route, 201, deadline);
    }

    private void Apply(Guid id, string method, string action, Guid? documentId, string? body)
    {
        var index = _items.FindIndex(item => item.Contract.Id == id);
        var item = _items[index];
        switch ((method, action))
        {
            case ("DELETE", ""):
                _items.RemoveAt(index);
                return;
            case ("PUT", ""):
                var save = JsonSerializer.Deserialize<ContractSaveDto>(body!, _json)!;
                _items[index] = item with { Contract = item.Contract with { Provider = save.Provider, ContractNumber = save.ContractNumber, Term = save.Term, Notice = save.Notice } };
                return;
            case ("POST", "confirm"):
                _items[index] = item with { Contract = item.Contract with { State = ContractStateDto.Active } };
                return;
            case ("POST", "end"):
                var end = JsonSerializer.Deserialize<ContractEndDto>(body!, _json)!;
                _items[index] = item with { Contract = item.Contract with { State = ContractStateDto.Ended, EndedOn = end.LastDay, NextCancellation = null } };
                return;
            case ("POST", "documents"):
                var link = JsonSerializer.Deserialize<ContractDocumentLinkDto>(body!, _json)!;
                var candidate = Candidates.First(document => document.Id == link.DocumentId);
                _items[index] = item with { Documents = [.. item.Documents, new ContractDocumentDto(candidate.Id, candidate.Title, candidate.ReceivedAt, false)] };
                return;
            case ("DELETE", "documents"):
                _items[index] = item with { Documents = [.. item.Documents.Where(document => document.DocumentId != documentId)] };
                return;
        }
    }

    private static Task JsonAsync(IRoute route, int status, object body) => route.FulfillAsync(new RouteFulfillOptions
    {
        Status = status,
        ContentType = status >= 400 ? "application/problem+json" : "application/json",
        Body = JsonSerializer.Serialize(status >= 400 ? new { } : body, _json),
    });
}
