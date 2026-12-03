using Microsoft.Playwright;
using NoMorePaper.UI.Tests.Hosting;
using Xunit;

namespace NoMorePaper.UI.Tests.Contracts;

/// <summary>The contracts page: summary, suggestions, table with filter and the cost overview (Stitch 22a, M6 track A).</summary>
public sealed class ContractsPageTests(ServerFixture server)
{
    private static ILocator Status(IPage page) => page.Locator("main .live-region").First;

    private static ILocator Heading(IPage page, string name) => page.GetByRole(AriaRole.Heading, new() { Name = name, Exact = true });

    [Fact]
    public async Task List_ShowsTheSummary_TheSuggestion_TheTable_AndTheCostOverview()
    {
        await using var session = await FakeContracts.Sample().OpenAsync(server);
        var page = session.Page;

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Verträge");
        await Assertions.Expect(page.Locator(".ct-summary")).ToHaveTextAsync("3 Verträge, 1 Vorschlag zu prüfen, Kosten 2026: 2.200,00 €");
        var suggestion = page.GetByRole(AriaRole.Article);
        await Assertions.Expect(suggestion).ToHaveCountAsync(1);
        await Assertions.Expect(suggestion).ToContainTextAsync("Stadtwerke Nord");
        await Assertions.Expect(suggestion).ToContainTextAsync("Vertragsnummer ST-4711");
        await Assertions.Expect(suggestion.GetByRole(AriaRole.Group, new() { Name = "Aktionen für Stadtwerke Nord" }).GetByRole(AriaRole.Button))
            .ToHaveTextAsync(["Bestätigen", "Verwerfen"]);

        var table = page.GetByRole(AriaRole.Table, new() { Name = "Verträge mit Anbieter, Sparte, Nummer, Preis, Kündigung bis und Status" });
        await Assertions.Expect(table.GetByRole(AriaRole.Row)).ToHaveCountAsync(4);
        var row = table.GetByRole(AriaRole.Row).Filter(new() { HasText = "Vattenfall" });
        await Assertions.Expect(row).ToContainTextAsync("Strom");
        await Assertions.Expect(row).ToContainTextAsync("31,2 ct/kWh + 14,50 €/Monat");
        await Assertions.Expect(row).ToContainTextAsync("19.11.2027");
        await Assertions.Expect(row).ToContainTextAsync("Aktiv");
        await Assertions.Expect(table.GetByRole(AriaRole.Row).Filter(new() { HasText = "Wasserwerk Alt" })).ToContainTextAsync("Beendet");
        await Assertions.Expect(row.GetByRole(AriaRole.Link, new() { Name = "Vattenfall" })).ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex("^vertraege/[0-9a-f-]{36}$"));

        var costs = page.GetByRole(AriaRole.Table, new() { Name = "Kosten je Sparte und Jahr" });
        await Assertions.Expect(costs.GetByRole(AriaRole.Columnheader)).ToHaveTextAsync(["Sparte", "2025", "2026"]);
        await Assertions.Expect(costs.GetByRole(AriaRole.Row).Filter(new() { HasText = "Strom" })).ToContainTextAsync("1.300,00 € (geschätzt)");
        await Assertions.Expect(costs.GetByRole(AriaRole.Row).Last).ToContainTextAsync("Gesamt");
    }

    [Fact]
    public async Task SideNavigation_MarksContractsAsTheCurrentPage_OnEveryContractPage()
    {
        var fake = FakeContracts.Sample();
        foreach (var path in new[] { "/vertraege", "/vertraege/neu", $"/vertraege/{fake.Items[1].Contract.Id}" })
        {
            await using var session = await fake.OpenAsync(server, path: path);
            var nav = session.Page.GetByRole(AriaRole.Navigation, new() { Name = "Hauptnavigation" });

            await Assertions.Expect(nav.GetByRole(AriaRole.Link, new() { Name = "Verträge", Exact = true })).ToHaveAttributeAsync("aria-current", "page");
            await Assertions.Expect(nav.Locator("[aria-current=page]")).ToHaveCountAsync(1);
        }
    }

    [Fact]
    public async Task Filter_ShowsOnlyTheChosenCommodity()
    {
        await using var session = await FakeContracts.Sample().OpenAsync(server);
        var page = session.Page;

        await page.GetByLabel("Sparte", new() { Exact = true }).SelectOptionAsync("Gas");

        var table = page.GetByRole(AriaRole.Table, new() { Name = "Verträge mit Anbieter, Sparte, Nummer, Preis, Kündigung bis und Status" });
        await Assertions.Expect(table.GetByRole(AriaRole.Row)).ToHaveCountAsync(2);
        await Assertions.Expect(table).ToContainTextAsync("Erdgas Süd");
        await page.GetByLabel("Sparte", new() { Exact = true }).SelectOptionAsync("Water");
        await Assertions.Expect(table).Not.ToContainTextAsync("Erdgas Süd");
        await page.GetByLabel("Sparte", new() { Exact = true }).SelectOptionAsync("DistrictHeating");
        await Assertions.Expect(page.Locator(".ct-empty")).ToHaveTextAsync("Keine Verträge in dieser Sparte.");
    }

    [Fact]
    public async Task Confirm_CallsTheApi_SaysSo_AndFocusesMyContracts()
    {
        var fake = FakeContracts.Sample();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var id = fake.Items[0].Contract.Id;

        await page.GetByRole(AriaRole.Button, new() { Name = "Bestätigen" }).ClickAsync();

        await Assertions.Expect(Status(page)).ToHaveTextAsync("Vertrag bestätigt.");
        await Assertions.Expect(Heading(page, "Meine Verträge")).ToBeFocusedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Article)).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(".ct-summary")).ToHaveTextAsync("4 Verträge, Kosten 2026: 2.200,00 €");
        Assert.Equal([$"POST /api/contracts/{id}/confirm"], fake.Calls);
    }

    [Fact]
    public async Task Discard_AsksFirst_EscapeReturnsToTheCard_ConfirmDiscards()
    {
        var fake = FakeContracts.Sample();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var card = page.GetByRole(AriaRole.Article);

        await card.GetByRole(AriaRole.Button, new() { Name = "Verwerfen" }).ClickAsync();
        var question = card.GetByRole(AriaRole.Group, new() { Name = "Vorschlag verwerfen?" });
        await Assertions.Expect(question.GetByRole(AriaRole.Heading)).ToBeFocusedAsync();
        await Assertions.Expect(question.GetByRole(AriaRole.Button)).ToHaveTextAsync(["Abbrechen", "Verwerfen"]);

        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(question).ToHaveCountAsync(0);
        await Assertions.Expect(card.GetByRole(AriaRole.Heading, new() { Name = "Stadtwerke Nord" })).ToBeFocusedAsync();
        Assert.Empty(fake.Calls);

        await card.GetByRole(AriaRole.Button, new() { Name = "Verwerfen" }).ClickAsync();
        await question.GetByRole(AriaRole.Button, new() { Name = "Verwerfen" }).ClickAsync();

        await Assertions.Expect(Status(page)).ToHaveTextAsync("Vorschlag verworfen.");
        await Assertions.Expect(page.GetByRole(AriaRole.Article)).ToHaveCountAsync(0);
        Assert.Single(fake.Calls);
    }

    [Fact]
    public async Task ARefusedConfirm_IsSaid_AndTheListLoadsAgain()
    {
        var fake = FakeContracts.Sample();
        fake.ActionStatus = 409;
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await page.GetByRole(AriaRole.Button, new() { Name = "Bestätigen" }).ClickAsync();

        await Assertions.Expect(page.Locator("main .live-region.form-error")).ToHaveTextAsync("Der Vertrag hat sich inzwischen geändert und wurde neu geladen.");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Stadtwerke Nord" })).ToBeFocusedAsync();
    }

    [Fact]
    public async Task ALoadError_OffersRetry_AndAnEmptyListAnInvitationToCreate()
    {
        var fake = new FakeContracts { ReadStatus = 500 };
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await Assertions.Expect(page.Locator(".nmp-notice-error")).ToContainTextAsync("Die Verträge konnten nicht geladen werden");
        fake.ReadStatus = 200;
        await page.GetByRole(AriaRole.Button, new() { Name = "Erneut versuchen" }).ClickAsync();

        await Assertions.Expect(page.Locator(".ct-empty")).ToHaveTextAsync("Noch keine Verträge. Lege einen an.");
        await Assertions.Expect(Heading(page, "Verträge")).ToBeFocusedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Neuer Vertrag" })).ToHaveAttributeAsync("href", "vertraege/neu");
    }
}
