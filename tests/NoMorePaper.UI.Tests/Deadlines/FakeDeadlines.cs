using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.UI.Tests.Deadlines;

/// <summary>
/// An in-browser stand-in for the deadlines API: it keeps the list and the kind settings, answers the calls of the
/// deadlines page and the settings page and applies them, so the page's reload after each action sees what the
/// server would answer. The browser's clock stands still on <see cref="Today"/> (noon, local time).
/// </summary>
internal sealed class FakeDeadlines(params DeadlineDto[] deadlines)
{
    /// <summary>A Monday; the sample deadlines of Stitch 17 lie around it.</summary>
    public static readonly DateOnly Today = new(2026, 12, 14);

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    private readonly List<DeadlineDto> _items = [.. deadlines];

    /// <summary>The calls that change something, as "METHOD path" (ids as written in the URL).</summary>
    public List<string> Calls { get; } = [];

    /// <summary>The bodies of the PUT calls, in order.</summary>
    public List<string> Bodies { get; } = [];

    /// <summary>Answer of the list call; anything but 200 shows the load error.</summary>
    public int ListStatus { get; set; } = 200;

    /// <summary>Answer of confirm, dismiss, done, reopen and change (204 applies it, 409: changed meanwhile).</summary>
    public int ActionStatus { get; set; } = 204;

    public int KindsStatus { get; set; } = 200;

    public int KindsSaveStatus { get; set; } = 204;

    public List<DeadlineKindSettingDto> Kinds { get; } =
    [
        new(DeadlineKindDto.Payment, DeadlineAdoptionDto.Automatic, 3),
        new(DeadlineKindDto.Cancellation, DeadlineAdoptionDto.Automatic, 14),
        new(DeadlineKindDto.Appointment, DeadlineAdoptionDto.Automatic, 1),
        new(DeadlineKindDto.Expiry, DeadlineAdoptionDto.AfterConfirmation, 30),
        new(DeadlineKindDto.Objection, DeadlineAdoptionDto.Automatic, 7),
        new(DeadlineKindDto.Submission, DeadlineAdoptionDto.AfterConfirmation, 7),
        new(DeadlineKindDto.Other, DeadlineAdoptionDto.Never, 3),
    ];

    public IReadOnlyList<DeadlineDto> Items => _items;

    public static DeadlineDto Entry(
        string document, DateOnly due, DeadlineKindDto kind = DeadlineKindDto.Payment, string? correspondent = null,
        string? what = null, decimal? euro = null, TimeOnly? time = null, bool automatic = false, bool inCalendar = false,
        DeadlineStateDto state = DeadlineStateDto.Open, bool canEdit = true, Guid? documentId = null) =>
        new(Guid.NewGuid(), documentId ?? Guid.NewGuid(), document, kind, due, time, what, euro is { } value ? new MoneyDto(value, "EUR") : null,
            state, automatic, Past: false, canEdit, inCalendar, correspondent);

    /// <summary>The deadlines of Stitch 17: one new, one overdue, two this week, two later, one done.</summary>
    public static FakeDeadlines Sample() => new(
        Entry("Rechnung Dezember", new(2026, 12, 15), correspondent: "Stadtwerke", euro: 84.20m, automatic: true, inCalendar: true),
        Entry("Steuerbescheid", new(2026, 12, 11), DeadlineKindDto.Objection, "Finanzamt", "Einkommensteuer-Bescheid"),
        Entry("Terminzettel", new(2026, 12, 16), DeadlineKindDto.Appointment, "Zahnarzt", time: new(10, 30), inCalendar: true),
        Entry("Schreiben Hausverwaltung", new(2026, 12, 17), DeadlineKindDto.Submission, "Hausverwaltung", "Nebenkostenbelege"),
        Entry("Personalausweis-Kopie", new(2027, 1, 14), DeadlineKindDto.Expiry, "Personalausweis", "Gültigkeit", inCalendar: true),
        Entry("Versicherungspolice", new(2027, 1, 31), DeadlineKindDto.Cancellation, "Haftpflichtversicherung", "Jahresvertrag"),
        Entry("Stromabrechnung", new(2026, 12, 1), correspondent: "Stadtwerke", state: DeadlineStateDto.Done));

    public async Task<BrowserSession> OpenAsync(
        ServerFixture server, string culture = SupportedCultures.German, int? width = null, string path = "/fristen")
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
        await page.RouteAsync(new Regex(@"/api/deadlines\?done=(true|false)$"), route =>
        {
            var done = route.Request.Url.EndsWith("true", StringComparison.Ordinal);
            var visible = _items.Where(item => item.State == DeadlineStateDto.Open || (done && item.State == DeadlineStateDto.Done));
            return JsonAsync(route, ListStatus, visible.ToList());
        });
        await page.RouteAsync(new Regex("/api/deadlines/[0-9a-f-]{36}(/(confirm|dismiss|done|reopen))?$"), route =>
        {
            var request = route.Request;
            var id = Guid.Parse(Regex.Match(request.Url, "[0-9a-f-]{36}").Value);
            var action = Regex.Match(request.Url, "(confirm|dismiss|done|reopen)$").Value;
            return (request.Method, action) switch
            {
                ("POST", not "") => RespondAsync(route, ActionStatus, () => Apply(id, action)),
                ("PUT", "") => RespondAsync(route, ActionStatus, () => Change(id, request.PostData!)),
                _ => route.FallbackAsync(),
            };
        });
        await page.RouteAsync(new Regex("/api/deadlines/upcoming$"), route => JsonAsync(route, ListStatus, Upcoming()));
        await page.RouteAsync(new Regex("/api/documents/[0-9a-f-]{36}/deadlines$"), route =>
        {
            var document = Guid.Parse(Regex.Match(route.Request.Url, "[0-9a-f-]{36}").Value);
            return route.Request.Method switch
            {
                "GET" => JsonAsync(route, ListStatus, _items.Where(item => item.DocumentId == document && item.State != DeadlineStateDto.Dismissed).ToList()),
                "POST" => AddAsync(route, document),
                _ => route.FallbackAsync(),
            };
        });
        await page.RouteAsync(new Regex("/api/account/deadline-kinds$"), route => route.Request.Method switch
        {
            "GET" => JsonAsync(route, KindsStatus, Kinds),
            "PUT" => RespondAsync(route, KindsSaveStatus, () => SaveKinds(route.Request.PostData!)),
            _ => route.FallbackAsync(),
        });
    }

    // The start page's card: what the server answers for the same list (open, from today within 14 days, at most five).
    private UpcomingDeadlinesDto Upcoming() => new(
        _items.Count(item => item.State == DeadlineStateDto.Open && item.DueDate < Today),
        [.. _items
            .Where(item => item.State == DeadlineStateDto.Open && item.DueDate >= Today && item.DueDate <= Today.AddDays(14))
            .OrderBy(item => item.DueDate).Take(5)]);

    private Task AddAsync(IRoute route, Guid document)
    {
        var request = route.Request;
        Calls.Add($"POST {new Uri(request.Url).AbsolutePath}");
        Bodies.Add(request.PostData ?? string.Empty);
        if (ActionStatus != 204)
        {
            return JsonAsync(route, ActionStatus, new { });
        }

        var create = JsonSerializer.Deserialize<DeadlineCreateDto>(request.PostData!, _json)!;
        var added = Entry("Neues Dokument", create.DueDate, create.Kind, what: create.What, time: create.DueTime, documentId: document);
        _items.Add(added);
        return JsonAsync(route, 201, added);
    }

    private static Task JsonAsync(IRoute route, int status, object body) => route.FulfillAsync(new RouteFulfillOptions
    {
        Status = status,
        ContentType = status >= 400 ? "application/problem+json" : "application/json",
        Body = JsonSerializer.Serialize(status >= 400 ? new { } : body, _json),
    });

    private Task RespondAsync(IRoute route, int status, Action apply)
    {
        var request = route.Request;
        Calls.Add($"{request.Method} {new Uri(request.Url).AbsolutePath}");
        if (request.Method == "PUT")
        {
            Bodies.Add(request.PostData ?? string.Empty);
        }

        if (status == 204)
        {
            apply();
        }

        return route.FulfillAsync(new RouteFulfillOptions
        {
            Status = status,
            ContentType = status >= 400 ? "application/problem+json" : "application/json",
            Body = status == 204 ? null : "{}",
        });
    }

    private void Apply(Guid id, string action)
    {
        var index = _items.FindIndex(item => item.Id == id);
        var item = _items[index];
        _items[index] = action switch
        {
            "confirm" => item with { Automatic = false },
            "dismiss" => item with { State = DeadlineStateDto.Dismissed, Automatic = false },
            "done" => item with { State = DeadlineStateDto.Done },
            _ => item with { State = DeadlineStateDto.Open },
        };
    }

    // Changing counts as confirming, as on the server.
    private void Change(Guid id, string body)
    {
        var change = JsonSerializer.Deserialize<DeadlineChangeDto>(body, _json)!;
        var index = _items.FindIndex(item => item.Id == id);
        _items[index] = _items[index] with
        {
            Kind = change.Kind, DueDate = change.DueDate, DueTime = change.DueTime, What = change.What, Automatic = false,
        };
    }

    private void SaveKinds(string body)
    {
        var settings = JsonSerializer.Deserialize<DeadlineKindSettingDto[]>(body, _json)!;
        Kinds.Clear();
        Kinds.AddRange(settings);
    }
}
