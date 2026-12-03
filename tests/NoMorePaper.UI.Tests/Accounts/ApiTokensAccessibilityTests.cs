using Microsoft.Playwright;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Accounts;

/// <summary>axe-core finds no violations on the account page with the access keys, in both languages and every state.</summary>
public sealed class ApiTokensAccessibilityTests(ServerFixture server)
{
    private static async Task WaitForCardAsync(IPage page) =>
        await page.Locator("section[aria-labelledby=tok-heading] :is(.tok-card, .tok-empty)").First.WaitForAsync();

    [Theory]
    [InlineData(SupportedCultures.German)]
    [InlineData(SupportedCultures.English)]
    public async Task ListAndForm_HaveNoAxeViolations(string culture)
    {
        await using var session = await FakeApiTokens.Sample().OpenAsync(server, culture);
        await WaitForCardAsync(session.Page);

        await AxeCheck.NoViolationsAsync(session.Page);
    }

    [Theory]
    [InlineData(SupportedCultures.German)]
    [InlineData(SupportedCultures.English)]
    public async Task EmptyList_HasNoAxeViolations(string culture)
    {
        await using var session = await new FakeApiTokens().OpenAsync(server, culture);
        await WaitForCardAsync(session.Page);

        await AxeCheck.NoViolationsAsync(session.Page);
    }

    [Theory]
    [InlineData(SupportedCultures.German)]
    [InlineData(SupportedCultures.English)]
    public async Task OneTimeKey_HasNoAxeViolations(string culture)
    {
        await using var session = await FakeApiTokens.Sample().OpenAsync(server, culture);
        var page = session.Page;
        await WaitForCardAsync(page);

        await page.Locator("#tok-name").FillAsync("Flur");
        await page.GetByRole(AriaRole.Button, new() { Name = culture == SupportedCultures.German ? "Neuen Schlüssel erstellen" : "Create new key" }).ClickAsync();
        await page.Locator("#tok-secret").WaitForAsync();

        await AxeCheck.NoViolationsAsync(page);
    }

    [Theory]
    [InlineData(SupportedCultures.German)]
    [InlineData(SupportedCultures.English)]
    public async Task RevokeQuestion_HasNoAxeViolations(string culture)
    {
        await using var session = await FakeApiTokens.Sample().OpenAsync(server, culture);
        var page = session.Page;
        await WaitForCardAsync(page);

        await page.Locator("section[aria-labelledby=tok-heading] tbody button").First.ClickAsync();
        await page.Locator("#tok-revoke-confirm-heading").WaitForAsync();

        await AxeCheck.NoViolationsAsync(page);
    }

    [Fact]
    public async Task NarrowScreen_HasNoAxeViolations_AndNothingScrollsSideways()
    {
        await using var session = await FakeApiTokens.Sample().OpenAsync(server, width: 375);
        var page = session.Page;
        await WaitForCardAsync(page);

        await AxeCheck.NoViolationsAsync(page);
        var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > document.documentElement.clientWidth");
        Assert.False(overflow);
    }
}
