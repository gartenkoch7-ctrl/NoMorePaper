using Microsoft.Playwright;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Contracts;

/// <summary>axe-core finds no violations on the three contract pages, in both languages and each state.</summary>
public sealed class ContractsAccessibilityTests(ServerFixture server)
{
    public static TheoryData<string> Cultures() => new(SupportedCultures.All);

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task List_HasNoAxeViolations(string culture)
    {
        await using var session = await FakeContracts.Sample().OpenAsync(server, culture);
        var page = session.Page;
        await Assertions.Expect(page.GetByRole(AriaRole.Article)).ToHaveCountAsync(1);

        await AxeCheck.NoViolationsAsync(page);

        await page.GetByRole(AriaRole.Article).GetByRole(AriaRole.Button).Last.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Group, new() { Name = culture == SupportedCultures.German ? "Vorschlag verwerfen?" : "Discard suggestion?" })).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(page);
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task Detail_WithTheFormAndTheEndQuestion_HasNoAxeViolations(string culture)
    {
        var fake = FakeContracts.Sample();
        await using var session = await fake.OpenAsync(server, culture, $"/vertraege/{fake.Items[1].Contract.Id}");
        var page = session.Page;
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync("Vattenfall");
        await AxeCheck.NoViolationsAsync(page);

        await page.Locator("#ct-end").ClickAsync();
        await Assertions.Expect(page.Locator("#ct-end-day")).ToBeFocusedAsync();
        await AxeCheck.NoViolationsAsync(page);

        await page.Locator("#ct-edit").ClickAsync();
        await Assertions.Expect(page.Locator("form.ct-form")).ToBeVisibleAsync();
        await page.Locator("#ct-edit-form-provider").FillAsync(string.Empty);
        await page.Locator("#ct-edit-form-save").ClickAsync();
        await Assertions.Expect(page.Locator(".ct-field-error")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(page);
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task Create_HasNoAxeViolations(string culture)
    {
        await using var session = await new FakeContracts().OpenAsync(server, culture, "/vertraege/neu");
        await Assertions.Expect(session.Page.Locator("form.ct-form")).ToBeVisibleAsync();

        await AxeCheck.NoViolationsAsync(session.Page);
    }
}
