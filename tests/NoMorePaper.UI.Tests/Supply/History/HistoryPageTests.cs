using Microsoft.Playwright;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Supply.History;

/// <summary>The history page: summary, chart and table with the same numbers, keyboard in the chart, choices, empty state, axe.</summary>
public sealed class HistoryPageTests(ServerFixture server)
{
    private const string Point = "[data-chart-point]";

    public static TheoryData<string> Cultures() => new(SupportedCultures.All);

    [Fact]
    public async Task ShowsSummaryChartAndTable_WithTheSameNumbers()
    {
        var fake = new FakeHistory();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Verlauf: Strom");
        await Assertions.Expect(page).ToHaveTitleAsync("Verlauf: Strom – Stadtwerke Beispiel");
        await Assertions.Expect(page.Locator(".hist-summary-text")).ToHaveTextAsync(
            "Der Arbeitspreis stieg von 27,8 ct/kWh im Oktober 2026 auf 31,2 ct/kWh im Dezember 2026, das sind +12,2 %.");
        await Assertions.Expect(page.GetByText("Preiserhöhung")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Messung erfassen" }))
            .ToHaveAttributeAsync("href", $"vertraege/{fake.ContractId}/messung");

        var table = page.GetByRole(AriaRole.Table);
        await Assertions.Expect(table.Locator("caption")).ToContainTextAsync("Verlauf je Monat");
        await Assertions.Expect(table.Locator("tbody tr")).ToHaveCountAsync(3);
        await Assertions.Expect(table.Locator("tbody tr").Nth(1)).ToContainTextAsync("Gestiegen (+7,9 %)");
        await Assertions.Expect(table.Locator("tbody tr").Nth(2)).ToContainTextAsync("zu prüfen");

        var points = page.Locator(Point);
        await Assertions.Expect(points).ToHaveCountAsync(3);
        string[] values = ["27,8", "30,0", "31,2"];
        for (var i = 0; i < values.Length; i++)
        {
            await Assertions.Expect(points.Nth(i)).ToHaveTextAsync(values[i]);
            await Assertions.Expect(table.Locator("tbody tr").Nth(i).Locator("td").First).ToHaveTextAsync(values[i]);
        }

        await Assertions.Expect(points.First).ToHaveAttributeAsync("aria-label", "Oktober 2026, 27,8 ct/kWh, Arbeitspreis");
        await Assertions.Expect(points.Last).ToHaveAttributeAsync("aria-label", "Dezember 2026, 31,2 ct/kWh, Arbeitspreis, zu prüfen");
        await Assertions.Expect(page.GetByRole(AriaRole.Group, new() { Name = "Diagramm Arbeitspreis in ct/kWh: 3 Punkte von Oktober 2026 bis Dezember 2026" }))
            .ToBeVisibleAsync();
    }

    [Fact]
    public async Task TheChart_IsOneTabStop_AndTheArrowKeysGoFromPointToPoint()
    {
        await using var session = await new FakeHistory().OpenAsync(server);
        var page = session.Page;
        var points = page.Locator(Point);
        await Assertions.Expect(points).ToHaveCountAsync(3);
        await Assertions.Expect(page.Locator($"{Point}[tabindex='0']")).ToHaveCountAsync(1);

        await page.Locator("#hist-view").FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(points.First).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await Assertions.Expect(points.Nth(1)).ToBeFocusedAsync();
        await Assertions.Expect(page.Locator(".hist-overlay")).ToContainTextAsync("November 2026, 30,0 ct/kWh, Arbeitspreis");

        await page.Keyboard.PressAsync("End");
        await Assertions.Expect(points.Last).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Assertions.Expect(points.Last).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Home");
        await Assertions.Expect(points.First).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await Assertions.Expect(points.First).ToBeFocusedAsync();

        // The point last visited stays the chart's tab stop; Tab leaves the chart for the table.
        await page.Keyboard.PressAsync("ArrowDown");
        await Assertions.Expect(points.Nth(1)).ToHaveAttributeAsync("tabindex", "0");
        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(page.Locator(".hist-table-scroll")).ToBeFocusedAsync();
    }

    [Fact]
    public async Task ChoosingAView_LoadsIt_AndTheFocusStaysOnTheChoice()
    {
        var fake = new FakeHistory();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        await Assertions.Expect(page.Locator(Point)).ToHaveCountAsync(3);

        await page.Locator("#hist-view").FocusAsync();
        await page.Locator("#hist-view").SelectOptionAsync("Consumption");

        await Assertions.Expect(page.Locator(Point)).ToHaveCountAsync(2);
        await Assertions.Expect(page.Locator(".hist-summary-text")).ToContainTextAsync("Zusammen 510 kWh in 2 Monaten.");
        await Assertions.Expect(page.Locator(Point).First).ToHaveAttributeAsync("aria-label", "Oktober 2026, 250 kWh, Verbrauch");
        await Assertions.Expect(page.GetByRole(AriaRole.Table).Locator("tbody tr").Nth(1)).ToContainTextAsync("keine Angabe");
        await Assertions.Expect(page.Locator("#hist-view")).ToBeFocusedAsync();
        Assert.Equal(["range=ThreeYears&view=WorkingPrice", "range=ThreeYears&view=Consumption"], fake.Queries);
    }

    [Fact]
    public async Task ANewModel_StartsTheChartsTabStopAtTheFirstPointAgain()
    {
        await using var session = await new FakeHistory().OpenAsync(server);
        var page = session.Page;
        var points = page.Locator(Point);
        await Assertions.Expect(points).ToHaveCountAsync(3);
        await points.First.FocusAsync();
        await page.Keyboard.PressAsync("End");
        await Assertions.Expect(points.Last).ToHaveAttributeAsync("tabindex", "0");

        await page.Locator("#hist-view").SelectOptionAsync("Consumption");

        await Assertions.Expect(points).ToHaveCountAsync(2);
        await Assertions.Expect(page.Locator($"{Point}[tabindex='0']")).ToHaveCountAsync(1);
        await Assertions.Expect(points.First).ToHaveAttributeAsync("tabindex", "0");
    }

    [Fact]
    public async Task TryAgain_WhenItWorked_MovesFocusToTheHeading_AndSaysSo()
    {
        await using var session = await new FakeHistory { FailRequests = 1 }.OpenAsync(server);
        var page = session.Page;
        await Assertions.Expect(page.Locator("#hist-retry")).ToBeVisibleAsync();

        await page.Locator("#hist-retry").ClickAsync();

        await Assertions.Expect(page.Locator(Point)).ToHaveCountAsync(3);
        await Assertions.Expect(page.Locator("#hist-retry")).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator("#hist-heading")).ToBeFocusedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Verlauf aktualisiert");
    }

    [Fact]
    public async Task TryAgain_WhenItFailsAgain_KeepsTheFocusOnTheButton()
    {
        await using var session = await new FakeHistory { FailRequests = 2 }.OpenAsync(server);
        var page = session.Page;
        await Assertions.Expect(page.Locator("#hist-retry")).ToBeVisibleAsync();

        await page.Locator("#hist-retry").ClickAsync();

        await Assertions.Expect(page.Locator("#hist-retry")).ToBeFocusedAsync();
        await Assertions.Expect(page.Locator(Point)).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task WithTooFewValues_ItSaysSo_AndLinksToTheMeasurement()
    {
        var fake = new FakeHistory { OneValue = true };
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await Assertions.Expect(page.Locator("#hist-empty")).ToHaveTextAsync(
            "Für Diagramm und Zusammenfassung braucht es mindestens zwei Werte für „Arbeitspreis“; im Zeitraum gibt es 1.");
        await Assertions.Expect(page.Locator(Point)).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Table).Locator("tbody tr")).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator(".hist-card").First.GetByRole(AriaRole.Link, new() { Name = "Messung erfassen" }))
            .ToHaveAttributeAsync("href", $"vertraege/{fake.ContractId}/messung");
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task HasNoAxeViolations_WithChartAndWithTooFewValues(string culture)
    {
        await using (var session = await new FakeHistory().OpenAsync(server, culture))
        {
            await Assertions.Expect(session.Page.Locator(Point)).ToHaveCountAsync(3);
            await session.Page.Locator(Point).First.FocusAsync();
            await Assertions.Expect(session.Page.Locator(".hist-overlay")).ToBeVisibleAsync();
            await AxeCheck.NoViolationsAsync(session.Page);
        }

        await using var empty = await new FakeHistory { OneValue = true }.OpenAsync(server, culture);
        await Assertions.Expect(empty.Page.Locator("#hist-empty")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(empty.Page);
    }
}
