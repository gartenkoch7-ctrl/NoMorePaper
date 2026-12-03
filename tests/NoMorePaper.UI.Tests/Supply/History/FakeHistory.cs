using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.UI.Tests.Supply.History;

/// <summary>
/// An in-browser stand-in for the history API: answers <c>/api/history/contracts/{id}</c> with the range and view asked
/// for. The sample has three months of electricity at 27,8, 30,0 and 31,2 ct/kWh; the middle month has no consumption.
/// </summary>
internal sealed class FakeHistory
{
    public static readonly DateOnly Today = new(2026, 12, 14);

    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web);

    public Guid ContractId { get; } = Guid.NewGuid();

    /// <summary>The queries asked, e.g. "range=ThreeYears&amp;view=WorkingPrice".</summary>
    public List<string> Queries { get; } = [];

    /// <summary>Only the first month: too few values for chart and summary.</summary>
    public bool OneValue { get; set; }

    /// <summary>How many of the first requests fail with a server error.</summary>
    public int FailRequests { get; set; }

    public async Task<BrowserSession> OpenAsync(ServerFixture server, string culture = SupportedCultures.German)
    {
        var accounts = new FakeAccounts();
        return await server.OpenAsync($"/vertraege/{ContractId}/verlauf", culture, signedIn: true, prepare: async page =>
        {
            await page.Clock.SetFixedTimeAsync(Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T12:00:00");
            await accounts.InstallAsync(page, signedIn: true);
            await page.RouteAsync(new Regex(@"/api/history/contracts/[0-9a-f-]{36}"), HandleAsync);
        });
    }

    private Task HandleAsync(IRoute route)
    {
        var query = new Uri(route.Request.Url).Query.TrimStart('?');
        Queries.Add(query);
        if (Queries.Count <= FailRequests)
        {
            return route.FulfillAsync(new RouteFulfillOptions { Status = 500, ContentType = "application/json", Body = "{}" });
        }

        var values = query.Split('&').Select(part => part.Split('=')).ToDictionary(part => part[0], part => part[1]);
        var history = History(Enum.Parse<HistoryRangeDto>(values["range"]), Enum.Parse<HistoryViewDto>(values["view"]));
        return route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = JsonSerializer.Serialize(history, s_json),
        });
    }

    private UtilityHistoryDto History(HistoryRangeDto range, HistoryViewDto view)
    {
        HistoryPointDto[] points =
        [
            Point(new DateOnly(2026, 10, 1), 250m, 0.278m, null, false),
            Point(new DateOnly(2026, 11, 1), null, 0.30m, new HistoryChangeDto(0.0791m, HistoryDirectionDto.Rose), false),
            Point(new DateOnly(2026, 12, 1), 260m, 0.312m, new HistoryChangeDto(0.04m, HistoryDirectionDto.Rose), true),
        ];
        if (view == HistoryViewDto.Consumption)
        {
            // November has no consumption, so no change in that view.
            points[1] = points[1] with { Change = null };
        }

        var shown = OneValue ? points[..1] : points;
        var summary = OneValue
            ? null
            : view == HistoryViewDto.Consumption
                ? new HistorySummaryDto(shown[0].From, 250m, shown[2].From, 260m, new HistoryChangeDto(0.04m, HistoryDirectionDto.Rose), 510m, 2)
                : new HistorySummaryDto(shown[0].From, 0.278m, shown[2].From, 0.312m, new HistoryChangeDto(0.1223m, HistoryDirectionDto.Rose), null, 3);
        var comparison = new HistoryComparisonDto(
            0.30m, 0.312m, false, new HistoryChangeDto(0.04m, HistoryDirectionDto.Rose),
            new TariffPriceDto(new DateOnly(2026, 12, 1), 0.312m),
            new TariffPriceDto(new DateOnly(2026, 11, 1), 0.30m), new HistoryChangeDto(0.04m, HistoryDirectionDto.Rose),
            null, null);
        return new UtilityHistoryDto(
            ContractId, "Stadtwerke Beispiel", CommodityDto.Electricity, UnitDto.KilowattHour, UnitDto.KilowattHour, "EUR",
            range, view, HistoryStepDto.Month, shown, summary, comparison);
    }

    private static HistoryPointDto Point(DateOnly from, decimal? consumption, decimal working, HistoryChangeDto? change, bool review) => new(
        from,
        from.AddMonths(1).AddDays(-1),
        consumption,
        working,
        12.9m,
        consumption is { } amount ? decimal.Round(((amount * working) + 12.9m) / amount, 6) : null,
        consumption is { } used ? new MoneyDto(decimal.Round((used * working) + 12.9m, 2), "EUR") : null,
        change,
        review);
}
