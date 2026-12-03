using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using NoMorePaper.Contracts.Calendar;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Deadlines;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.UI.Tests.Calendar;

/// <summary>
/// An in-browser stand-in for <c>/api/account/calendar</c> on the deadline settings page: it keeps the state,
/// applies a connect or disconnect it accepts, so the section's reload sees what the server would answer, and
/// refuses a connect with the words the server uses.
/// </summary>
internal sealed class FakeCalendar
{
    public const string Path = "/fristen/einstellungen";

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    public CalendarConnectionDto State { get; set; } = new(CalendarStatusDto.NotConnected, null, 0);

    /// <summary>Answer of the state call; anything but 200 shows the load error.</summary>
    public int StatusCode { get; set; } = 200;

    /// <summary>The word of a refused connect ("auth", "unreachable", "invalid") with its field, or null to accept it.</summary>
    public (string Field, string Word)? Refusal { get; set; }

    /// <summary>Answer of the disconnect: 204 applies it, 502 says iCloud cannot be reached.</summary>
    public int DisconnectStatus { get; set; } = 204;

    /// <summary>How long the disconnect takes to answer, to act while it is under way.</summary>
    public TimeSpan DisconnectDelay { get; set; }

    /// <summary>The calls that change something, as "METHOD", in order.</summary>
    public List<string> Calls { get; } = [];

    public List<string> Bodies { get; } = [];

    public static CalendarConnectionDto Connected(CalendarStatusDto status = CalendarStatusDto.Ok, int events = 4) =>
        new(status, new DateTimeOffset(2026, 12, 14, 6, 15, 0, TimeSpan.Zero), events);

    public async Task<BrowserSession> OpenAsync(ServerFixture server, string culture = SupportedCultures.German, int? width = null)
    {
        var accounts = new FakeAccounts();
        return await server.OpenAsync(Path, culture, signedIn: true, prepare: async page =>
        {
            if (width is { } w)
            {
                await page.SetViewportSizeAsync(w, 900);
            }

            await accounts.InstallAsync(page, signedIn: true);
            await new FakeDeadlines().InstallAsync(page);
            await InstallAsync(page);
        });
    }

    public Task InstallAsync(IPage page) => page.RouteAsync(new Regex("/api/account/calendar$"), route => route.Request.Method switch
    {
        "GET" => FulfillAsync(route, StatusCode, StatusCode == 200 ? JsonSerializer.Serialize(State, _json) : "{}"),
        "PUT" => ConnectAsync(route),
        "DELETE" => DisconnectAsync(route),
        _ => route.FallbackAsync(),
    });

    private Task ConnectAsync(IRoute route)
    {
        Calls.Add("PUT");
        Bodies.Add(route.Request.PostData ?? string.Empty);
        if (Refusal is { } refusal)
        {
            var problem = new { status = 400, errors = new Dictionary<string, string[]> { [refusal.Field] = [refusal.Word] } };
            return FulfillAsync(route, 400, JsonSerializer.Serialize(problem, _json));
        }

        State = new(CalendarStatusDto.Ok, null, 0);
        return FulfillAsync(route, 204, null);
    }

    private async Task DisconnectAsync(IRoute route)
    {
        Calls.Add("DELETE");
        await Task.Delay(DisconnectDelay);
        if (DisconnectStatus == 204)
        {
            State = new(CalendarStatusDto.NotConnected, null, 0);
        }

        await FulfillAsync(route, DisconnectStatus, DisconnectStatus == 204 ? null : "{}");
    }

    private static Task FulfillAsync(IRoute route, int status, string? body) => route.FulfillAsync(new RouteFulfillOptions
    {
        Status = status,
        ContentType = status >= 400 ? "application/problem+json" : "application/json",
        Body = body,
    });
}
