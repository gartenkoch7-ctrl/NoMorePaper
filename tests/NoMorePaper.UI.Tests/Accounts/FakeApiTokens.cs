using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using NoMorePaper.Contracts.Accounts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.UI.Tests.Accounts;

/// <summary>
/// An in-browser stand-in for the access keys API of the account: it keeps the list, makes a key on POST and removes
/// one on DELETE, so the card's reload after each action sees what the server would answer.
/// </summary>
internal sealed class FakeApiTokens(params ApiTokenDto[] tokens)
{
    public const string Secret = "nmp_TESTSECRET7K3M9P2Q5R8T4V6W1X0Y3Z5A2B4C6D8E9F7G";

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    private static readonly object _invalidName = new { errors = new { name = new[] { "invalid" } } };
    private readonly List<ApiTokenDto> _items = [.. tokens];

    /// <summary>The calls that change something, as "METHOD path".</summary>
    public List<string> Calls { get; } = [];

    public List<string> Bodies { get; } = [];

    public int ListStatus { get; set; } = 200;

    /// <summary>Answer of the create call: 200 makes the key, 409 is the limit, 400 a refused name.</summary>
    public int CreateStatus { get; set; } = 200;

    public int RevokeStatus { get; set; } = 204;

    /// <summary>After a created key the list call fails (a network blip between the two calls).</summary>
    public bool FailListAfterCreate { get; set; }

    public IReadOnlyList<ApiTokenDto> Items => _items;

    /// <summary>A key that was revoked elsewhere (another tab).</summary>
    public void Remove(Guid id) => _items.RemoveAll(item => item.Id == id);

    public static ApiTokenDto Token(string name, bool includePrivate = false, DateTimeOffset? lastUsed = null) =>
        new(Guid.NewGuid(), name, includePrivate, new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero), lastUsed);

    /// <summary>The two keys of Stitch 21.</summary>
    public static FakeApiTokens Sample() => new(
        Token("Wohnzimmer-Tablet", lastUsed: new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero)),
        Token("Home Assistant Küche", includePrivate: true));

    /// <summary>The account page, signed in, with this fake behind the card; the clipboard is recorded in <c>window.__copied</c>.</summary>
    public async Task<BrowserSession> OpenAsync(
        ServerFixture server, string culture = SupportedCultures.German, int? width = null, bool clipboardWorks = true)
    {
        var accounts = new FakeAccounts();
        return await server.OpenAsync("/konto", culture, signedIn: true, prepare: async page =>
        {
            if (width is { } w)
            {
                await page.SetViewportSizeAsync(w, 900);
            }

            await page.AddInitScriptAsync(
                "window.__copied = null; Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText: text => "
                + (clipboardWorks ? "{ window.__copied = text; return Promise.resolve(); }" : "Promise.reject(new Error('denied'))") + " } });");
            await accounts.InstallAsync(page, signedIn: true);
            await InstallAsync(page);
        });
    }

    public async Task InstallAsync(IPage page)
    {
        await page.RouteAsync(new Regex("/api/account/api-tokens$"), route => route.Request.Method switch
        {
            "GET" => JsonAsync(route, ListStatus, ListStatus >= 400 ? new { } : _items),
            "POST" => CreateAsync(route),
            _ => route.FallbackAsync(),
        });
        await page.RouteAsync(new Regex("/api/account/api-tokens/[0-9a-f-]+$"), route => route.Request.Method != "DELETE"
            ? route.FallbackAsync()
            : RevokeAsync(route));
    }

    private static Task JsonAsync(IRoute route, int status, object body) => route.FulfillAsync(new RouteFulfillOptions
    {
        Status = status,
        ContentType = status >= 400 ? "application/problem+json" : "application/json",
        Headers = new Dictionary<string, string> { ["Cache-Control"] = "no-store" },
        Body = JsonSerializer.Serialize(body, _json),
    });

    private Task CreateAsync(IRoute route)
    {
        Calls.Add("POST " + new Uri(route.Request.Url).AbsolutePath);
        Bodies.Add(route.Request.PostData ?? string.Empty);
        if (CreateStatus != 200)
        {
            // As the server: a validation problem on the field "name".
            return JsonAsync(route, CreateStatus, CreateStatus == 400 ? _invalidName : new { });
        }

        var create = JsonSerializer.Deserialize<ApiTokenCreateDto>(route.Request.PostData!, _json)!;
        var made = Token(create.Name, create.IncludePrivate);
        _items.Add(made);
        if (FailListAfterCreate)
        {
            ListStatus = 500;
        }

        return JsonAsync(route, 200, new ApiTokenCreatedDto(made, Secret));
    }

    private Task RevokeAsync(IRoute route)
    {
        var path = new Uri(route.Request.Url).AbsolutePath;
        Calls.Add("DELETE " + path);
        if (RevokeStatus == 204)
        {
            var id = Guid.Parse(path[(path.LastIndexOf('/') + 1)..]);
            _items.RemoveAll(item => item.Id == id);
        }

        return route.FulfillAsync(new RouteFulfillOptions
        {
            Status = RevokeStatus,
            ContentType = RevokeStatus >= 400 ? "application/problem+json" : "application/json",
            Body = RevokeStatus == 204 ? null : "{}",
        });
    }
}
