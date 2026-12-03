using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Contracts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.UI.Tests.Supply.Alerts;

/// <summary>
/// An in-browser stand-in for the notes API (M6 track G) beside <see cref="FakeContracts"/>: it answers the notes of a
/// contract and keeps the settings the page saves, so a test sees what was sent.
/// </summary>
internal sealed class FakeAlerts(FakeContracts contracts)
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    public FakeContracts Contracts { get; } = contracts;

    public List<ContractAlertDto> Alerts { get; } = [];

    public AlertSettingsDto Settings { get; private set; } = new(true, true, true, 3m, 25m);

    /// <summary>The changing calls as "METHOD path".</summary>
    public List<string> Calls { get; } = [];

    /// <summary>Answer of "PUT settings"; 200-299 applies it.</summary>
    public int ActionStatus { get; set; } = 204;

    /// <summary>Answer of the notes and the settings reads; anything but 200 shows the load error.</summary>
    public int ReadStatus { get; set; } = 200;

    public static ContractAlertDto PriceIncrease => new(ContractAlertKindDto.PriceIncrease, new DateOnly(2027, 4, 1), 0.33m, 0.30m, 0.1m, "EUR");

    public static ContractAlertDto PrepaymentTooHigh => new(ContractAlertKindDto.PrepaymentTooHigh, null, 1800m, 1215m, 0.4815m, "EUR");

    public async Task<BrowserSession> OpenAsync(ServerFixture server, string path, string culture = SupportedCultures.German)
    {
        var accounts = new FakeAccounts();
        return await server.OpenAsync(path, culture, signedIn: true, prepare: async page =>
        {
            await page.Clock.SetFixedTimeAsync(FakeContracts.Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + "T12:00:00");
            await accounts.InstallAsync(page, signedIn: true);
            await Contracts.InstallAsync(page);

            // Registered last, so these win over the contracts fake for the same address.
            await page.RouteAsync(new Regex(@"/api/contracts/[0-9a-f-]{36}/alerts$"), route => JsonAsync(route, ReadStatus, Alerts));
            await page.RouteAsync(new Regex(@"/api/alert-settings$"), HandleSettingsAsync);
        });
    }

    private Task HandleSettingsAsync(IRoute route)
    {
        var request = route.Request;
        if (request.Method == "GET")
        {
            return JsonAsync(route, ReadStatus, Settings);
        }

        Calls.Add($"{request.Method} {new Uri(request.Url).AbsolutePath}");
        if (ActionStatus is >= 200 and < 300)
        {
            Settings = JsonSerializer.Deserialize<AlertSettingsDto>(request.PostData!, _json)!;
            return route.FulfillAsync(new RouteFulfillOptions { Status = 204 });
        }

        return JsonAsync(route, ActionStatus, new { });
    }

    private static Task JsonAsync(IRoute route, int status, object body) => route.FulfillAsync(new RouteFulfillOptions
    {
        Status = status,
        ContentType = status >= 400 ? "application/problem+json" : "application/json",
        Body = JsonSerializer.Serialize(status >= 400 ? new { } : body, _json),
    });
}
