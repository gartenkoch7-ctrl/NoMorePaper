using Microsoft.Playwright;
using NoMorePaper.UI.Tests.Hosting;
using Xunit;

namespace NoMorePaper.UI.Tests.Contracts;

/// <summary>Creating a contract by hand (Stitch 22c, M6 track A).</summary>
public sealed class ContractCreatePageTests(ServerFixture server)
{
    [Fact]
    public async Task TheForm_ChecksTheFields_ThenCreatesTheContract_AndOpensItsPage()
    {
        var fake = new FakeContracts();
        await using var session = await fake.OpenAsync(server, path: "/vertraege/neu");
        var page = session.Page;

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Neuer Vertrag");
        await Assertions.Expect(page.GetByLabel("Anbieter", new() { Exact = true })).ToBeFocusedAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Vertrag anlegen" }).ClickAsync();
        await Assertions.Expect(page.Locator(".ct-field-error")).ToContainTextAsync("Bitte einen Anbieter");
        Assert.Empty(fake.Calls);

        await page.GetByLabel("Anbieter", new() { Exact = true }).FillAsync("Stadtwerke Sued");
        await page.GetByLabel("Sparte", new() { Exact = true }).SelectOptionAsync("Gas");
        await page.GetByLabel("Vertragsnummer").FillAsync("G-42");
        await page.GetByLabel("Vertragsbeginn").FillAsync("2026-01-01");
        await page.GetByLabel("Erste Laufzeit in Monaten").FillAsync("12");
        await page.GetByLabel("Verlängerung in Monaten").FillAsync("12");
        await page.GetByLabel("Anzahl").FillAsync("6");
        await page.GetByLabel("Monatlicher Abschlag in Euro").FillAsync("85,50");
        await page.GetByRole(AriaRole.Button, new() { Name = "Vertrag anlegen" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/vertraege/[0-9a-f-]{36}$"));
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Stadtwerke Sued – Gas");
        var body = fake.Bodies.Single();
        Assert.Contains("\"provider\":\"Stadtwerke Sued\"", body, StringComparison.Ordinal);
        Assert.Contains("\"commodity\":\"Gas\"", body, StringComparison.Ordinal);
        Assert.Contains("85.5", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cancel_ReturnsToTheList()
    {
        await using var session = await new FakeContracts().OpenAsync(server, path: "/vertraege/neu");
        var page = session.Page;

        await page.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/vertraege$"));
    }

    [Fact]
    public async Task ARefusedCreate_IsSaid_AndTheFormKeepsWhatWasTyped()
    {
        var fake = new FakeContracts { ActionStatus = 400 };
        await using var session = await fake.OpenAsync(server, path: "/vertraege/neu");
        var page = session.Page;

        await page.GetByLabel("Anbieter", new() { Exact = true }).FillAsync("Stadtwerke Sued");
        await page.GetByRole(AriaRole.Button, new() { Name = "Vertrag anlegen" }).ClickAsync();

        await Assertions.Expect(page.Locator("main .live-region.form-error")).Not.ToBeEmptyAsync();
        await Assertions.Expect(page.GetByLabel("Anbieter", new() { Exact = true })).ToHaveValueAsync("Stadtwerke Sued");
    }
}
