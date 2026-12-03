using Microsoft.Playwright;
using NoMorePaper.Contracts.Calendar;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Calendar;

/// <summary>"Anmeldung abgelehnt": Apple refused the app-specific password, the section offers "Neu verbinden".</summary>
public sealed class CalendarRejectedTests(ServerFixture server)
{
    private const string AppleId = "anna@example.com";
    private const string Password = "abcd-efgh-ijkl-mnop";

    public static TheoryData<string> Cultures() => new(SupportedCultures.All);

    private static FakeCalendar Rejected() => new() { State = FakeCalendar.Connected(CalendarStatusDto.AuthFailed, events: 2) };

    private static ILocator Section(IPage page) => page.GetByRole(AriaRole.Region, new() { Name = "iCloud-Kalender" });

    [Fact]
    public async Task Rejected_SaysSoInWords_AndOffersFormReconnectAndDisconnect()
    {
        await using var session = await Rejected().OpenAsync(server);
        var page = session.Page;
        var section = Section(page);

        await Assertions.Expect(section.Locator(".cal-status")).ToHaveTextAsync("Anmeldung abgelehnt");
        await Assertions.Expect(section.Locator(".cal-status svg")).ToHaveAttributeAsync("aria-hidden", "true");
        await Assertions.Expect(section).ToContainTextAsync("Apple hat das App-spezifische Passwort abgelehnt. Gib ein neues ein, um die Verbindung zu erneuern.");
        await Assertions.Expect(section.GetByRole(AriaRole.Textbox, new() { Name = "Apple-ID" })).ToHaveCountAsync(1);
        await Assertions.Expect(page.GetByLabel("App-spezifisches Passwort", new() { Exact = true })).ToHaveAttributeAsync("type", "password");
        await Assertions.Expect(section.GetByRole(AriaRole.Button, new() { Name = "Neu verbinden" })).ToHaveCountAsync(1);
        await Assertions.Expect(section.GetByRole(AriaRole.Button, new() { Name = "Trennen" })).ToHaveCountAsync(1);
        await Assertions.Expect(section.Locator(".nmp-notice-error")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Reconnect_ByKeyboard_SendsBoth_ShowsConnected_AndFocusesDisconnect()
    {
        var fake = Rejected();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var section = Section(page);

        await page.Locator("#cal-apple-id").FillAsync(AppleId);
        await page.Locator("#cal-password").FillAsync(Password);
        await page.Keyboard.PressAsync("Enter");

        await Assertions.Expect(section.Locator(".cal-status")).ToHaveTextAsync("Verbunden");
        await Assertions.Expect(section.GetByRole(AriaRole.Button, new() { Name = "Neu verbinden" })).ToHaveCountAsync(0);
        await Assertions.Expect(section.GetByRole(AriaRole.Button, new() { Name = "Trennen" })).ToBeFocusedAsync();
        await Assertions.Expect(section.Locator(".live-region:not(.form-error)")).ToHaveTextAsync("Kalender verbunden.");
        Assert.Equal(["PUT"], fake.Calls);
        Assert.Contains($"\"appleId\":\"{AppleId}\"", fake.Bodies[0], StringComparison.Ordinal);
        Assert.Contains($"\"appPassword\":\"{Password}\"", fake.Bodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reconnect_Refused_IsSaidAtThePasswordField_WhichIsCleared()
    {
        var fake = Rejected();
        fake.Refusal = ("appPassword", "auth");
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await page.Locator("#cal-apple-id").FillAsync(AppleId);
        await page.Locator("#cal-password").FillAsync(Password);
        await Section(page).GetByRole(AriaRole.Button, new() { Name = "Neu verbinden" }).ClickAsync();

        await Assertions.Expect(page.Locator("#cal-password")).ToBeFocusedAsync();
        await Assertions.Expect(page.Locator("#cal-password")).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(page.Locator("#cal-password")).ToHaveValueAsync(string.Empty);
        await Assertions.Expect(Section(page).Locator(".live-region.form-error")).ToHaveCountAsync(1);
        await Assertions.Expect(Section(page).Locator(".live-region.form-error")).Not.ToBeEmptyAsync();
        await Assertions.Expect(Section(page).Locator(".cal-status")).ToHaveTextAsync("Anmeldung abgelehnt");
    }

    [Fact]
    public async Task DisconnectQuestion_HidesTheForm_UntilCancelled()
    {
        await using var session = await Rejected().OpenAsync(server);
        var section = Section(session.Page);

        await section.GetByRole(AriaRole.Button, new() { Name = "Trennen" }).ClickAsync();
        await Assertions.Expect(section.Locator(".nmp-confirm")).ToHaveCountAsync(1);
        await Assertions.Expect(section.Locator("#cal-password")).ToHaveCountAsync(0);

        await section.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" }).ClickAsync();
        await Assertions.Expect(section.Locator("#cal-password")).ToHaveCountAsync(1);
        await Assertions.Expect(section.GetByRole(AriaRole.Button, new() { Name = "Trennen" })).ToBeFocusedAsync();
    }

    [Fact]
    public async Task EnglishTexts_AreUsed()
    {
        await using var session = await Rejected().OpenAsync(server, SupportedCultures.English);
        var section = session.Page.GetByRole(AriaRole.Region, new() { Name = "iCloud calendar" });

        await Assertions.Expect(section.Locator(".cal-status")).ToHaveTextAsync("Sign-in rejected");
        await Assertions.Expect(section).ToContainTextAsync("Apple rejected the app-specific password.");
        await Assertions.Expect(section.GetByRole(AriaRole.Button, new() { Name = "Reconnect" })).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task Rejected_HasNoAxeViolations(string culture)
    {
        await using var session = await Rejected().OpenAsync(server, culture);
        var page = session.Page;
        await Assertions.Expect(page.Locator("#cal-password")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(page);

        await page.Locator(".cal-form button[type=submit]").ClickAsync();
        await Assertions.Expect(page.Locator(".cal-section .live-region.form-error")).Not.ToBeEmptyAsync();
        await AxeCheck.NoViolationsAsync(page);
    }
}
