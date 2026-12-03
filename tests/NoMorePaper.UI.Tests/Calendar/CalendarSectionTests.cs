using Microsoft.Playwright;
using NoMorePaper.Contracts.Calendar;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Calendar;

/// <summary>"iCloud-Kalender" on the deadline settings page (Stitch 18, M5 P2c).</summary>
public sealed class CalendarSectionTests(ServerFixture server)
{
    private const string AppleId = "anna@example.com";
    private const string Password = "abcd-efgh-ijkl-mnop";

    private static ILocator Section(IPage page) => page.GetByRole(AriaRole.Region, new() { Name = "iCloud-Kalender" });

    private static ILocator AppleIdField(IPage page) => Section(page).GetByRole(AriaRole.Textbox, new() { Name = "Apple-ID" });

    private static ILocator PasswordField(IPage page) => Section(page).Locator("#cal-password");

    private static ILocator Error(IPage page) => Section(page).Locator(".live-region.form-error");

    [Fact]
    public async Task NotConnected_SaysSoInWords_AndOffersTheForm()
    {
        await using var session = await new FakeCalendar().OpenAsync(server);
        var page = session.Page;
        var section = Section(page);

        await Assertions.Expect(section.Locator(".cal-status")).ToHaveTextAsync("Nicht verbunden");
        await Assertions.Expect(section).ToContainTextAsync("nur Titel und ein Link");
        await Assertions.Expect(AppleIdField(page)).ToHaveAttributeAsync("autocomplete", "off");
        await Assertions.Expect(PasswordField(page)).ToHaveAttributeAsync("type", "password");
        await Assertions.Expect(PasswordField(page)).ToHaveAttributeAsync("autocomplete", "off");
        await Assertions.Expect(page.GetByLabel("App-spezifisches Passwort", new() { Exact = true })).ToHaveAccessibleDescriptionAsync(
            "Erzeuge es unter appleid.apple.com, nicht dein normales Passwort");
        await Assertions.Expect(section.GetByRole(AriaRole.Button, new() { Name = "Trennen" })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Connect_SendsBoth_ShowsTheNewState_AndFocusesDisconnect()
    {
        var fake = new FakeCalendar();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var section = Section(page);

        await AppleIdField(page).FillAsync($" {AppleId} ");
        await PasswordField(page).FillAsync(Password);
        await section.GetByRole(AriaRole.Button, new() { Name = "Verbinden" }).ClickAsync();

        await Assertions.Expect(section.Locator(".cal-status")).ToHaveTextAsync("Verbunden");
        await Assertions.Expect(section.Locator(".cal-facts")).ToContainTextAsync("Noch kein Abgleich");
        await Assertions.Expect(section.Locator(".cal-facts")).ToContainTextAsync("0 Termine im Kalender");
        await Assertions.Expect(section.GetByRole(AriaRole.Button, new() { Name = "Trennen" })).ToBeFocusedAsync();
        await Assertions.Expect(section.Locator(".live-region:not(.form-error)")).ToHaveTextAsync("Kalender verbunden.");
        Assert.Equal(["PUT"], fake.Calls);
        Assert.Contains($"\"appleId\":\"{AppleId}\"", fake.Bodies[0], StringComparison.Ordinal);
        Assert.Contains($"\"appPassword\":\"{Password}\"", fake.Bodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEmptyField_IsNamed_AndFocused_WithoutAsking()
    {
        var fake = new FakeCalendar();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await AppleIdField(page).FillAsync(AppleId);
        await Section(page).GetByRole(AriaRole.Button, new() { Name = "Verbinden" }).ClickAsync();

        await Assertions.Expect(Error(page)).ToHaveTextAsync("Fehler: Bitte fülle das Feld App-spezifisches Passwort aus.");
        await Assertions.Expect(PasswordField(page)).ToBeFocusedAsync();
        await Assertions.Expect(PasswordField(page)).ToHaveAttributeAsync("aria-invalid", "true");
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public async Task ARefusedPassword_IsSaidAtThePasswordField_WhichIsCleared()
    {
        var fake = new FakeCalendar { Refusal = ("appPassword", "auth") };
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await AppleIdField(page).FillAsync(AppleId);
        await PasswordField(page).FillAsync(Password);
        await Section(page).GetByRole(AriaRole.Button, new() { Name = "Verbinden" }).ClickAsync();

        await Assertions.Expect(Error(page)).ToHaveTextAsync(
            "Fehler: Apple-ID oder Passwort wurden nicht akzeptiert. Nimm ein app-spezifisches Passwort.");
        await Assertions.Expect(PasswordField(page)).ToBeFocusedAsync();
        await Assertions.Expect(PasswordField(page)).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(PasswordField(page)).ToHaveValueAsync(string.Empty);
        await Assertions.Expect(AppleIdField(page)).ToHaveValueAsync(AppleId);
    }

    [Fact]
    public async Task ICloudOutOfReach_IsSaidAtTheAppleIdField()
    {
        var fake = new FakeCalendar { Refusal = ("appleId", "unreachable") };
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await AppleIdField(page).FillAsync(AppleId);
        await PasswordField(page).FillAsync(Password);
        await Section(page).GetByRole(AriaRole.Button, new() { Name = "Verbinden" }).ClickAsync();

        await Assertions.Expect(Error(page)).ToHaveTextAsync("Fehler: iCloud ist nicht erreichbar. Bitte später erneut versuchen.");
        await Assertions.Expect(AppleIdField(page)).ToBeFocusedAsync();
        await Assertions.Expect(AppleIdField(page)).ToHaveAttributeAsync("aria-invalid", "true");
    }

    [Theory]
    [InlineData(CalendarStatusDto.Throttled, "Pausiert", "iCloud bittet um eine Pause. Der Abgleich wird später fortgesetzt.")]
    [InlineData(CalendarStatusDto.Failing, "Gestört", "Letzter Abgleich fehlgeschlagen: Verbindung gestört. Es wird erneut versucht.")]
    public async Task Connected_ShowsTheFacts_AndAProblemInWords(CalendarStatusDto status, string label, string problem)
    {
        await using var session = await new FakeCalendar { State = FakeCalendar.Connected(status, events: 1) }.OpenAsync(server);
        var section = Section(session.Page);

        await Assertions.Expect(section.Locator(".cal-status")).ToHaveTextAsync(label);
        await Assertions.Expect(section.Locator(".cal-facts")).ToContainTextAsync("Letzter Abgleich: ");
        await Assertions.Expect(section.Locator(".cal-facts")).ToContainTextAsync("1 Termin im Kalender");
        await Assertions.Expect(section.Locator(".nmp-notice-error")).ToContainTextAsync(problem);
        await Assertions.Expect(section.GetByRole(AriaRole.Textbox)).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Disconnect_AsksFirst_CancelReturnsFocus_ConfirmDisconnects()
    {
        var fake = new FakeCalendar { State = FakeCalendar.Connected() };
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var section = Section(page);
        var disconnect = section.GetByRole(AriaRole.Button, new() { Name = "Trennen" });

        await disconnect.ClickAsync();
        var question = section.GetByRole(AriaRole.Group, new() { Name = "Kalender trennen?" });
        await Assertions.Expect(question).ToContainTextAsync("Alle von NoMorePaper angelegten Termine werden aus dem Kalender gelöscht.");
        await question.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" }).ClickAsync();
        await Assertions.Expect(disconnect).ToBeFocusedAsync();
        Assert.Empty(fake.Calls);

        await disconnect.ClickAsync();
        await question.GetByRole(AriaRole.Button, new() { Name = "Trennen" }).ClickAsync();

        await Assertions.Expect(section.Locator(".cal-status")).ToHaveTextAsync("Nicht verbunden");
        await Assertions.Expect(AppleIdField(page)).ToBeFocusedAsync();
        await Assertions.Expect(section.Locator(".live-region:not(.form-error)")).ToHaveTextAsync("Kalender getrennt.");
        Assert.Equal(["DELETE"], fake.Calls);
    }

    [Fact]
    public async Task CancelWhileDisconnecting_ChangesNothing_TheCallFinishesAsAsked()
    {
        var fake = new FakeCalendar { State = FakeCalendar.Connected(), DisconnectDelay = TimeSpan.FromMilliseconds(4000) };
        await using var session = await fake.OpenAsync(server);
        var section = Section(session.Page);

        await section.GetByRole(AriaRole.Button, new() { Name = "Trennen" }).ClickAsync();
        var question = section.GetByRole(AriaRole.Group, new() { Name = "Kalender trennen?" });
        await question.GetByRole(AriaRole.Button, new() { Name = "Trennen" }).ClickAsync();
        await question.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" }).ClickAsync();

        await Assertions.Expect(question).ToBeVisibleAsync();
        await Assertions.Expect(section.Locator(".cal-status")).ToHaveTextAsync("Nicht verbunden");
        await Assertions.Expect(section.Locator(".live-region:not(.form-error)")).ToHaveTextAsync("Kalender getrennt.");
    }

    [Fact]
    public async Task DisconnectFailing_SaysSo_AndStaysConnected()
    {
        var fake = new FakeCalendar { State = FakeCalendar.Connected(), DisconnectStatus = 502 };
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var section = Section(page);

        await section.GetByRole(AriaRole.Button, new() { Name = "Trennen" }).ClickAsync();
        await section.GetByRole(AriaRole.Group, new() { Name = "Kalender trennen?" }).GetByRole(AriaRole.Button, new() { Name = "Trennen" }).ClickAsync();

        await Assertions.Expect(Error(page)).ToContainTextAsync("Fehler: ");
        await Assertions.Expect(section.GetByRole(AriaRole.Button, new() { Name = "Trennen" })).ToBeFocusedAsync();
        await Assertions.Expect(section.Locator(".cal-status")).ToHaveTextAsync("Verbunden");
    }

    [Fact]
    public async Task LoadError_OffersRetry()
    {
        var fake = new FakeCalendar { StatusCode = 500 };
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await Assertions.Expect(Section(page).Locator(".nmp-notice-error")).ToContainTextAsync("Der Kalender konnte nicht geladen werden");
        fake.StatusCode = 200;
        await Section(page).GetByRole(AriaRole.Button, new() { Name = "Erneut versuchen" }).ClickAsync();

        await Assertions.Expect(AppleIdField(page)).ToBeFocusedAsync();
    }

    [Fact]
    public async Task EnglishTexts_AreUsed()
    {
        await using var session = await new FakeCalendar { State = FakeCalendar.Connected(events: 2) }.OpenAsync(server, SupportedCultures.English);
        var section = session.Page.GetByRole(AriaRole.Region, new() { Name = "iCloud calendar" });

        await Assertions.Expect(section.Locator(".cal-status")).ToHaveTextAsync("Connected");
        await Assertions.Expect(section.GetByRole(AriaRole.Button, new() { Name = "Disconnect" })).ToBeVisibleAsync();
    }
}
