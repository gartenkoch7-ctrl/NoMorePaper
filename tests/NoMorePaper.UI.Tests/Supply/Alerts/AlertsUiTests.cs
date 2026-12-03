using Microsoft.Playwright;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Contracts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Supply.Alerts;

/// <summary>The notes on the contract page and the section "Hinweise" in the settings (Stitch 22b, 22h; M6 track G).</summary>
public sealed class AlertsUiTests(ServerFixture server)
{
    public static TheoryData<string> Cultures() => new(SupportedCultures.All);

    private static ILocator Settings(IPage page) => page.Locator("section.al-settings");

    private static ILocator Notes(IPage page) => page.Locator("section.al-section");

    private static FakeAlerts Sample()
    {
        var fake = new FakeAlerts(FakeContracts.Sample());
        fake.Alerts.AddRange([FakeAlerts.PriceIncrease, FakeAlerts.PrepaymentTooHigh]);
        return fake;
    }

    private static string DetailPath(FakeAlerts fake) => $"/vertraege/{fake.Contracts.Items[1].Contract.Id}";

    [Fact]
    public async Task TheContractPage_ListsTheNotes_EachWithSymbolWordAndSentence()
    {
        var fake = Sample();
        await using var session = await fake.OpenAsync(server, DetailPath(fake));
        var notes = Notes(session.Page);

        await Assertions.Expect(notes.GetByRole(AriaRole.Heading, new() { Name = "Hinweise" })).ToBeVisibleAsync();
        var items = notes.GetByRole(AriaRole.Listitem);
        await Assertions.Expect(items).ToHaveCountAsync(2);
        await Assertions.Expect(items.Nth(0)).ToContainTextAsync("Preiserhöhung");
        await Assertions.Expect(items.Nth(0)).ToContainTextAsync("Arbeitspreis von 0,30 EUR auf 0,33 EUR");
        await Assertions.Expect(items.Nth(1)).ToContainTextAsync("Abschlag zu hoch");
        await Assertions.Expect(items.Nth(1)).ToContainTextAsync("48,2 % darüber");
        await Assertions.Expect(items.Nth(0).Locator("svg")).ToHaveAttributeAsync("aria-hidden", "true");
    }

    [Fact]
    public async Task WithoutNotes_ThePageSaysSo()
    {
        var fake = new FakeAlerts(FakeContracts.Sample());
        await using var session = await fake.OpenAsync(server, DetailPath(fake));

        await Assertions.Expect(Notes(session.Page)).ToContainTextAsync("Keine Hinweise.");
        await Assertions.Expect(Notes(session.Page).GetByRole(AriaRole.Listitem)).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task TheNotes_AreInEnglish_InEnglish()
    {
        var fake = Sample();
        await using var session = await fake.OpenAsync(server, DetailPath(fake), SupportedCultures.English);

        await Assertions.Expect(Notes(session.Page).GetByRole(AriaRole.Heading, new() { Name = "Notes" })).ToBeVisibleAsync();
        await Assertions.Expect(Notes(session.Page)).ToContainTextAsync("Prepayment too high");
    }

    [Fact]
    public async Task ANotesLoadFailure_IsSaid_AndCanBeRetried()
    {
        var fake = Sample();
        fake.ReadStatus = 500;
        await using var session = await fake.OpenAsync(server, DetailPath(fake));
        var notes = Notes(session.Page);

        await Assertions.Expect(notes.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        fake.ReadStatus = 200;
        await notes.GetByRole(AriaRole.Button, new() { Name = "Erneut versuchen" }).ClickAsync();

        await Assertions.Expect(notes.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(2);
    }

    [Fact]
    public async Task TheSettings_ShowTheStoredValues()
    {
        var fake = Sample();
        await using var session = await fake.OpenAsync(server, "/einstellungen");
        var section = Settings(session.Page);

        await Assertions.Expect(section.GetByRole(AriaRole.Heading, new() { Name = "Hinweise" })).ToBeVisibleAsync();
        await Assertions.Expect(section.GetByLabel("Hinweis bei Preiserhöhung")).ToBeCheckedAsync();
        await Assertions.Expect(section.GetByLabel("Hinweis bei hohem Verbrauch")).ToBeCheckedAsync();
        await Assertions.Expect(section.GetByLabel("Hinweis bei unpassendem Abschlag")).ToBeCheckedAsync();
        await Assertions.Expect(section.GetByLabel("Schwelle hoher Verbrauch (Vielfaches des Medians)")).ToHaveValueAsync("3");
        await Assertions.Expect(section.GetByLabel("Abweichung Abschlag in Prozent")).ToHaveValueAsync("25");
    }

    [Fact]
    public async Task WithTheKeyboard_TheSettingsAreChanged_AndSaved()
    {
        var fake = Sample();
        await using var session = await fake.OpenAsync(server, "/einstellungen");
        var page = session.Page;
        var section = Settings(page);
        await section.GetByLabel("Hinweis bei Preiserhöhung").FocusAsync();

        await page.Keyboard.PressAsync("Space");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Control+A");
        await page.Keyboard.TypeAsync("4,5");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Control+A");
        await page.Keyboard.TypeAsync("40");
        await page.Keyboard.PressAsync("Enter");

        await Assertions.Expect(section.Locator(".live-region[role=status]")).ToHaveTextAsync("Einstellungen für Hinweise gespeichert.");
        Assert.Equal(["PUT /api/alert-settings"], fake.Calls);
        Assert.Equal(new AlertSettingsDto(false, true, true, 4.5m, 40m), fake.Settings);
    }

    [Theory]
    [InlineData("1", "25", "al-set-factor", "Schwelle hoher Verbrauch: bitte eine Zahl über 1 bis 100 eingeben.")]
    [InlineData("3", "12,5", "al-set-percent", "Abweichung Abschlag: bitte eine ganze Zahl von 1 bis 500 eingeben.")]
    public async Task ARefusedNumber_IsNamed_MarksTheField_TakesTheFocus_AndSendsNothing(string factor, string percent, string field, string message)
    {
        var fake = Sample();
        await using var session = await fake.OpenAsync(server, "/einstellungen");
        var section = Settings(session.Page);
        await section.GetByLabel("Schwelle hoher Verbrauch (Vielfaches des Medians)").FillAsync(factor);
        await section.GetByLabel("Abweichung Abschlag in Prozent").FillAsync(percent);

        await section.GetByRole(AriaRole.Button, new() { Name = "Hinweise speichern" }).ClickAsync();

        await Assertions.Expect(section.Locator(".live-region[role=alert]")).ToHaveTextAsync(message);
        await Assertions.Expect(section.Locator($"#{field}")).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(section.Locator($"#{field}")).ToBeFocusedAsync();
        await Assertions.Expect(section.Locator(".form-error").Filter(new() { HasText = message }).First).ToBeVisibleAsync();
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public async Task AFailedSave_IsSaidInTheAlert()
    {
        var fake = Sample();
        fake.ActionStatus = 400;
        await using var session = await fake.OpenAsync(server, "/einstellungen");
        var section = Settings(session.Page);

        await section.GetByRole(AriaRole.Button, new() { Name = "Hinweise speichern" }).ClickAsync();

        await Assertions.Expect(section.Locator(".live-region[role=alert]")).Not.ToBeEmptyAsync();
        await Assertions.Expect(section.Locator(".live-region[role=status]")).ToBeEmptyAsync();
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task TheSettings_AndTheContractNotes_HaveNoAxeViolations(string culture)
    {
        var fake = Sample();
        await using var settings = await fake.OpenAsync(server, "/einstellungen", culture);
        await Assertions.Expect(Settings(settings.Page).GetByRole(AriaRole.Checkbox).First).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(settings.Page);

        await using var detail = await fake.OpenAsync(server, DetailPath(fake), culture);
        await Assertions.Expect(Notes(detail.Page).GetByRole(AriaRole.Listitem).First).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(detail.Page);
    }
}
