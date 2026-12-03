using Microsoft.Playwright;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Contracts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Cancellation;

/// <summary>The section "Absender für Kündigungen" in the settings (Stitch 22h, M6 track E).</summary>
public sealed class SenderSettingsTests(ServerFixture server)
{
    public static TheoryData<string> Cultures() => new(SupportedCultures.All);

    private static ILocator Section(IPage page) => page.Locator("section.kd-settings");

    [Fact]
    public async Task TheSection_ShowsTheStoredSender_AndSaysTheAddressIsEncrypted()
    {
        var fake = new FakeCancellation(new FakeContracts(), FakeCancellation.Sender);
        await using var session = await fake.OpenAsync(server, "/einstellungen");
        var section = Section(session.Page);

        await Assertions.Expect(section.GetByRole(AriaRole.Heading, new() { Name = "Absender für Kündigungen" })).ToBeVisibleAsync();
        await Assertions.Expect(section.GetByLabel("Name")).ToHaveValueAsync("Anna Beispiel");
        await Assertions.Expect(section.GetByLabel("Straße und Hausnummer")).ToHaveValueAsync("Musterweg 12");
        await Assertions.Expect(section.GetByLabel("PLZ")).ToHaveValueAsync("12345");
        await Assertions.Expect(section.GetByLabel("Ort")).ToHaveValueAsync("Beispielstadt");
        await Assertions.Expect(section).ToContainTextAsync("Die Anschrift wird verschlüsselt gespeichert.");
        await Assertions.Expect(section.GetByLabel("Kundennummer")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task WithTheKeyboard_TheSenderIsSaved_AndTheSupplyPointIsKept()
    {
        var supply = new PostalAddressDto("Anna Beispiel", "Zählerweg 3", "54321", "Lieferstadt");
        var fake = new FakeCancellation(new FakeContracts());
        fake.SetSupplyPoint(supply);
        await using var session = await fake.OpenAsync(server, "/einstellungen");
        var page = session.Page;
        await Assertions.Expect(Section(page).GetByLabel("Name")).ToBeVisibleAsync();
        await Section(page).GetByLabel("Name").FocusAsync();

        await page.Keyboard.TypeAsync("Berta Muster");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.TypeAsync("Hauptstraße 5");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.TypeAsync("10115");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.TypeAsync("Berlin");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Enter");

        await Assertions.Expect(Section(page).Locator(".live-region[role=status]")).ToHaveTextAsync("Absender gespeichert.");
        Assert.Equal(["PUT /api/addresses"], fake.Calls);
        Assert.Equal(new AccountAddressesDto(new PostalAddressDto("Berta Muster", "Hauptstraße 5", "10115", "Berlin"), supply), fake.Addresses);
    }

    [Fact]
    public async Task EmptyingEverySenderField_SavesNoSender()
    {
        var fake = new FakeCancellation(new FakeContracts(), FakeCancellation.Sender);
        await using var session = await fake.OpenAsync(server, "/einstellungen");
        var section = Section(session.Page);
        foreach (var label in new[] { "Name", "Straße und Hausnummer", "PLZ", "Ort" })
        {
            await section.GetByLabel(label).FillAsync(string.Empty);
        }

        await section.GetByRole(AriaRole.Button, new() { Name = "Absender speichern" }).ClickAsync();

        await Assertions.Expect(section.Locator(".live-region[role=status]")).ToHaveTextAsync("Absender gespeichert.");
        Assert.Null(fake.Addresses.Sender);
    }

    [Fact]
    public async Task AFailedSave_IsSaidInTheAlert()
    {
        var fake = new FakeCancellation(new FakeContracts(), FakeCancellation.Sender) { ActionStatus = 400 };
        await using var session = await fake.OpenAsync(server, "/einstellungen");
        var section = Section(session.Page);

        await section.GetByRole(AriaRole.Button, new() { Name = "Absender speichern" }).ClickAsync();

        await Assertions.Expect(section.Locator(".live-region[role=alert]")).Not.ToBeEmptyAsync();
        await Assertions.Expect(section.Locator(".live-region[role=status]")).ToBeEmptyAsync();
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task TheSettings_HaveNoAxeViolations(string culture)
    {
        var fake = new FakeCancellation(new FakeContracts(), FakeCancellation.Sender);
        await using var session = await fake.OpenAsync(server, "/einstellungen", culture);
        await Assertions.Expect(Section(session.Page).GetByRole(AriaRole.Textbox).First).ToBeVisibleAsync();

        await AxeCheck.NoViolationsAsync(session.Page);
    }
}
