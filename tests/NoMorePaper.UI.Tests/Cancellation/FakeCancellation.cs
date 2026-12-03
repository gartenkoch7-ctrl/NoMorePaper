using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using NoMorePaper.Contracts.Cancellation;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Contracts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.UI.Tests.Cancellation;

/// <summary>
/// An in-browser stand-in for the cancellation and address API beside <see cref="FakeContracts"/>: the preview names the
/// missing sender values and puts the kind and the name into a short text, "create" refuses what the real server refuses
/// and answers a document id. It records the calls and the bodies, so a test sees what the page sent.
/// </summary>
internal sealed class FakeCancellation
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    public FakeCancellation(FakeContracts contracts, PostalAddressDto? sender = null)
    {
        Contracts = contracts;
        Addresses = new AccountAddressesDto(sender, null);
    }

    public FakeContracts Contracts { get; }

    public AccountAddressesDto Addresses { get; private set; }

    public Guid DocumentId { get; } = Guid.NewGuid();

    /// <summary>The changing calls as "METHOD path".</summary>
    public List<string> Calls { get; } = [];

    /// <summary>The request bodies of the changing calls.</summary>
    public List<string> Bodies { get; } = [];

    /// <summary>Answer of "create" and "PUT addresses"; 200-299 applies it.</summary>
    public int ActionStatus { get; set; } = 201;

    /// <summary>How long the preview of a kind takes to answer, so a test can make an old answer arrive after a newer one.</summary>
    public Dictionary<CancellationKindDto, int> PreviewDelayMs { get; } = [];

    /// <summary>Answer of "GET addresses"; anything but 200 shows the load error.</summary>
    public int AddressesStatus { get; set; } = 200;

    /// <summary>Effective date of the newest price notice the preview reports, whatever kind is previewed.</summary>
    public DateOnly? PriceNoticeFrom { get; set; }

    /// <summary>Number of preview requests so far.</summary>
    public int PreviewCount { get; private set; }

    /// <summary>Called with the running number of each preview request before it is answered; a test changes the page there.</summary>
    public Action<int, IPage>? OnPreview { get; set; }

    /// <summary>Awaited with the running number of a preview request before it is answered: a test holds the answer until it is ready.</summary>
    public Func<int, Task>? PreviewGate { get; set; }

    /// <summary>Delay of every preview answer, in addition to <see cref="PreviewDelayMs"/>.</summary>
    public int AllPreviewsDelayMs { get; set; }

    /// <summary>How many times "create" was asked.</summary>
    public int CreateCount => Calls.Count(call => call.StartsWith("POST", StringComparison.Ordinal) && call.EndsWith("/cancellation", StringComparison.Ordinal));

    public static PostalAddressDto Sender => new("Anna Beispiel", "Musterweg 12", "12345", "Beispielstadt");

    public void SetSupplyPoint(PostalAddressDto supplyPoint) => Addresses = Addresses with { SupplyPoint = supplyPoint };

    public async Task<BrowserSession> OpenAsync(ServerFixture server, string path, string culture = SupportedCultures.German)
    {
        var accounts = new FakeAccounts();
        return await server.OpenAsync(path, culture, signedIn: true, prepare: async page =>
        {
            await page.Clock.SetFixedTimeAsync(FakeContracts.Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + "T12:00:00");
            await accounts.InstallAsync(page, signedIn: true);
            await Contracts.InstallAsync(page);
            await page.RouteAsync(new Regex(@"/api/addresses$"), HandleAddressesAsync);
            await page.RouteAsync(new Regex(@"/api/contracts/[0-9a-f-]{36}/cancellation(/preview)?$"), HandleLetterAsync);
        });
    }

    private Task HandleAddressesAsync(IRoute route)
    {
        var request = route.Request;
        if (request.Method == "GET")
        {
            return JsonAsync(route, AddressesStatus, AddressesStatus >= 400 ? new { } : Addresses);
        }

        Calls.Add($"{request.Method} {new Uri(request.Url).AbsolutePath}");
        Bodies.Add(request.PostData ?? string.Empty);
        if (ActionStatus is >= 200 and < 300)
        {
            Addresses = JsonSerializer.Deserialize<AccountAddressesDto>(request.PostData!, _json)!;
            return route.FulfillAsync(new RouteFulfillOptions { Status = 204 });
        }

        return JsonAsync(route, ActionStatus, new { });
    }

    private async Task HandleLetterAsync(IRoute route)
    {
        var request = route.Request;
        var create = !request.Url.EndsWith("/preview", StringComparison.Ordinal);
        var body = JsonSerializer.Deserialize<CancellationRequestDto>(request.PostData!, _json)!;
        var missing = new List<LetterFieldDto>();
        if (string.IsNullOrWhiteSpace(body.Sender.Name))
        {
            missing.Add(LetterFieldDto.SenderName);
        }

        if (string.IsNullOrWhiteSpace(body.Sender.Street))
        {
            missing.Add(LetterFieldDto.SenderStreet);
        }

        var text = $"{body.Sender.Name}\n{body.Sender.Street}\n\nKündigung ({body.Kind})\n\nKunde: {body.CustomerNumber}";
        if (!create)
        {
            var number = ++PreviewCount;
            OnPreview?.Invoke(number, request.Frame.Page);
            if (PreviewGate is { } gate)
            {
                await gate(number);
            }

            if (PreviewDelayMs.TryGetValue(body.Kind, out var delay))
            {
                await Task.Delay(delay);
            }

            await Task.Delay(AllPreviewsDelayMs);
            await JsonAsync(route, 200, new CancellationPreviewDto(text, missing, PriceNoticeFrom));
            return;
        }

        Calls.Add($"POST {new Uri(request.Url).AbsolutePath}");
        Bodies.Add(request.PostData!);
        if (missing.Count > 0)
        {
            await JsonAsync(route, 400, new { });
            return;
        }

        await (ActionStatus is >= 200 and < 300 ? JsonAsync(route, 201, new CancellationCreatedDto(DocumentId)) : JsonAsync(route, ActionStatus, new { }));
    }

    private static Task JsonAsync(IRoute route, int status, object body) => route.FulfillAsync(new RouteFulfillOptions
    {
        Status = status,
        ContentType = status >= 400 ? "application/problem+json" : "application/json",
        Body = JsonSerializer.Serialize(status >= 400 ? new { } : body, _json),
    });
}
