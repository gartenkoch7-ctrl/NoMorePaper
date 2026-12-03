using Microsoft.Playwright;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Contracts;

/// <summary>"Tarife vergleichen" on the contract page opens the CHECK24 dialog (Stitch 22g, docs/kb/check24.md).</summary>
public sealed class ContractCheck24Tests(ServerFixture server)
{
    public static TheoryData<string> Cultures() => new(SupportedCultures.All);

    private static ILocator CompareButton(IPage page) => page.Locator("main section").Last.GetByRole(AriaRole.Button, new() { Name = "Tarife vergleichen" });

    private static async Task<(FakeCheck24 Check, BrowserSession Session)> OpenAsync(
        ServerFixture server, string culture = SupportedCultures.German, string? supplyPostalCode = "12345")
    {
        var fake = FakeContracts.Sample();
        var check = new FakeCheck24(supplyPostalCode is null ? null : FakeCheck24.Address(supplyPostalCode));
        var session = await fake.OpenAsync(server, culture, $"/vertraege/{fake.Items[1].Contract.Id}");
        await check.InstallAsync(session.Page);
        return (check, session);
    }

    [Fact]
    public async Task TheButton_OpensTheDialog_WithTheContractsValues_AndFocusOnItsHeading()
    {
        var (check, session) = await OpenAsync(server);
        await using var _ = session;
        var page = session.Page;
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeFocusedAsync();

        await CompareButton(page).ClickAsync();

        var dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading, new() { Name = "Tarife bei CHECK24 vergleichen" })).ToBeFocusedAsync();
        await Assertions.Expect(dialog.GetByLabel("Postleitzahl")).ToHaveValueAsync("12345");
        await Assertions.Expect(dialog.GetByLabel("Diese Adresse wird geöffnet")).ToHaveValueAsync(
            "https://energie.check24.de/ergebnis/strom/?totalconsumption=3650&zipcode=12345");
        Assert.Equal(1, check.AddressCalls);
        // Only the comparison values go to the own server: nothing of the contract (provider, number, price).
        Assert.All(check.LinkBodies, body =>
        {
            Assert.DoesNotContain("Vattenfall", body, StringComparison.Ordinal);
            Assert.DoesNotContain("V-100", body, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task TheLink_OpensInANewTab_WithoutALeak_AndEscapeReturnsFocusToTheButton()
    {
        var (_, session) = await OpenAsync(server);
        await using var _ = session;
        var page = session.Page;
        await CompareButton(page).ClickAsync();
        var link = page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Link, new() { Name = "Vergleich öffnen" });

        await Assertions.Expect(link).ToHaveAttributeAsync("target", "_blank");
        await Assertions.Expect(link).ToHaveAttributeAsync("rel", "noopener noreferrer");
        await Assertions.Expect(link).ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex(@"^https://energie\.check24\.de/"));

        await page.Keyboard.PressAsync("Escape");

        await Assertions.Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
        await Assertions.Expect(CompareButton(page)).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Cancel_ClosesTheDialog_AndReturnsFocusToTheButton()
    {
        var (_, session) = await OpenAsync(server);
        await using var _ = session;
        var page = session.Page;
        await CompareButton(page).ClickAsync();

        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Abbrechen" }).ClickAsync();

        await Assertions.Expect(CompareButton(page)).ToBeFocusedAsync();
    }

    [Fact]
    public async Task WithoutAPostcode_TheDialogAsks_AndTheLinkHasNoHrefWhileItIsInvalid()
    {
        var (_, session) = await OpenAsync(server, supplyPostalCode: null);
        await using var _ = session;
        var page = session.Page;
        await CompareButton(page).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        var postcode = dialog.GetByLabel("Postleitzahl");
        await Assertions.Expect(postcode).ToHaveValueAsync(string.Empty);

        await postcode.FillAsync("1234x");
        await postcode.BlurAsync();

        var link = dialog.GetByRole(AriaRole.Link, new() { Name = "Vergleich öffnen" });
        await Assertions.Expect(dialog.GetByText("Die Postleitzahl hat genau 5 Ziffern")).ToBeVisibleAsync();
        await Assertions.Expect(link).ToHaveAttributeAsync("aria-disabled", "true");
        await Assertions.Expect(link).Not.ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex(".+"));
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task TheOpenDialog_HasNoAxeViolations(string culture)
    {
        var (_, session) = await OpenAsync(server, culture);
        await using var _ = session;
        var page = session.Page;
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync("Vattenfall");
        await page.Locator("main section").Last.GetByRole(AriaRole.Button, new() { Name = culture == SupportedCultures.German ? "Tarife vergleichen" : "Compare tariffs" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Link)).ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex("check24"));

        await AxeCheck.NoViolationsAsync(page);
    }
}
