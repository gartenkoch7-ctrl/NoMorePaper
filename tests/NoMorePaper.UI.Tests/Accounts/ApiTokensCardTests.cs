using Microsoft.Playwright;
using NoMorePaper.UI.Tests.Hosting;
using Xunit;

namespace NoMorePaper.UI.Tests.Accounts;

/// <summary>The card "Home Assistant" of the account page: the access keys (Stitch 21, M5 P3b).</summary>
public sealed class ApiTokensCardTests(ServerFixture server)
{
    private const string Card = "section[aria-labelledby=tok-heading]";

    private static ILocator CardOf(IPage page) => page.Locator(Card);

    private static ILocator Focused(IPage page) => page.Locator(":focus");

    [Fact]
    public async Task List_ShowsNameCreatedLastUsedAndPrivate_InATableWithCaptionAndHeaders()
    {
        await using var session = await FakeApiTokens.Sample().OpenAsync(server);
        var card = CardOf(session.Page);

        await Assertions.Expect(card.GetByRole(AriaRole.Heading, new() { Name = "Home Assistant", Level = 2 })).ToBeVisibleAsync();
        await Assertions.Expect(card.GetByRole(AriaRole.Table, new() { Name = "Zugriffsschlüssel für Home Assistant" })).ToBeVisibleAsync();
        await Assertions.Expect(card.GetByRole(AriaRole.Columnheader))
            .ToHaveTextAsync(["Name", "Angelegt", "Zuletzt benutzt", "Berechtigung", "Private Fristen", "Aktion"]);
        await Assertions.Expect(card.GetByRole(AriaRole.Rowheader)).ToHaveTextAsync(["Wohnzimmer-Tablet", "Home Assistant Küche"]);
        var kitchen = card.GetByRole(AriaRole.Row).Filter(new() { HasText = "Home Assistant Küche" });
        await Assertions.Expect(kitchen).ToContainTextAsync("20.11.2026");
        await Assertions.Expect(kitchen).ToContainTextAsync("noch nie");
        await Assertions.Expect(kitchen).ToContainTextAsync("Ja");
        var tablet = card.GetByRole(AriaRole.Row).Filter(new() { HasText = "Wohnzimmer-Tablet" });
        await Assertions.Expect(tablet).ToContainTextAsync("02.12.2026");
        await Assertions.Expect(tablet).ToContainTextAsync("Nein");
    }

    [Fact]
    public async Task NoKeys_SaysSo_WithoutATable_AndTheFormStays()
    {
        await using var session = await new FakeApiTokens().OpenAsync(server);
        var card = CardOf(session.Page);

        await Assertions.Expect(card.GetByText("Noch keine Zugriffsschlüssel.")).ToBeVisibleAsync();
        await Assertions.Expect(card.GetByRole(AriaRole.Table)).ToHaveCountAsync(0);
        await Assertions.Expect(card.GetByRole(AriaRole.Textbox, new() { Name = "Name des Schlüssels" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task LoadError_IsAnnounced_AndRetryLoadsAgain()
    {
        var fake = FakeApiTokens.Sample();
        fake.ListStatus = 500;
        await using var session = await fake.OpenAsync(server);
        var card = CardOf(session.Page);

        await Assertions.Expect(card.Locator(".nmp-notice-error")).ToContainTextAsync("Die Zugriffsschlüssel konnten nicht geladen werden");
        fake.ListStatus = 200;
        await card.GetByRole(AriaRole.Button, new() { Name = "Erneut versuchen" }).ClickAsync();

        await Assertions.Expect(card.GetByRole(AriaRole.Table)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Create_SendsNameAndSwitch_ShowsTheKeyOnce_FocusGoesToItsHeading_AndTheListGrows()
    {
        var fake = FakeApiTokens.Sample();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var card = CardOf(page);

        await card.GetByRole(AriaRole.Textbox, new() { Name = "Name des Schlüssels" }).FillAsync("Flur-Display");
        await card.GetByRole(AriaRole.Checkbox, new() { Name = "Auch meine privaten Fristen" }).CheckAsync();
        await card.GetByRole(AriaRole.Button, new() { Name = "Neuen Schlüssel erstellen" }).ClickAsync();

        var created = card.GetByRole(AriaRole.Group, new() { Name = "Neuer Zugriffsschlüssel" });
        await Assertions.Expect(created).ToBeVisibleAsync();
        await Assertions.Expect(created.GetByRole(AriaRole.Heading, new() { Level = 3 })).ToBeFocusedAsync();
        await Assertions.Expect(created).ToContainTextAsync("Kopiere den Schlüssel jetzt. Er wird nur dieses eine Mal angezeigt.");
        var secret = created.GetByRole(AriaRole.Textbox, new() { Name = "Zugriffsschlüssel" });
        await Assertions.Expect(secret).ToHaveValueAsync(FakeApiTokens.Secret);
        await Assertions.Expect(secret).ToHaveAttributeAsync("readonly", "");
        await Assertions.Expect(card.GetByRole(AriaRole.Rowheader)).ToHaveTextAsync(["Wohnzimmer-Tablet", "Home Assistant Küche", "Flur-Display"]);
        await Assertions.Expect(card.Locator("[role=status]").First).ToHaveTextAsync("Zugriffsschlüssel erstellt.");
        Assert.Equal(["POST /api/account/api-tokens"], fake.Calls);
        Assert.Equal("{\"name\":\"Flur-Display\",\"includePrivate\":true,\"scope\":\"Read\"}", fake.Bodies.Single());
        await Assertions.Expect(card.GetByRole(AriaRole.Textbox, new() { Name = "Name des Schlüssels" })).ToHaveValueAsync(string.Empty);
        await Assertions.Expect(card.GetByRole(AriaRole.Checkbox, new() { Name = "Auch meine privaten Fristen" })).Not.ToBeCheckedAsync();
    }

    [Fact]
    public async Task Copy_PutsTheKeyOnTheClipboard_AndSaysCopied_OrSaysItFailed()
    {
        await using var session = await new FakeApiTokens().OpenAsync(server);
        var page = session.Page;
        var card = CardOf(page);
        await CreateAsync(card, "Küche");

        await card.GetByRole(AriaRole.Button, new() { Name = "Kopieren" }).ClickAsync();

        await Assertions.Expect(card.Locator(".tok-copied [role=status]")).ToHaveTextAsync("Kopiert");
        Assert.Equal(FakeApiTokens.Secret, await page.EvaluateAsync<string>("window.__copied"));
    }

    [Fact]
    public async Task Copy_Refused_SaysSo_AndFocusGoesToTheFieldToCopyByHand()
    {
        await using var session = await new FakeApiTokens().OpenAsync(server, clipboardWorks: false);
        var card = CardOf(session.Page);
        await CreateAsync(card, "Küche");

        await card.GetByRole(AriaRole.Button, new() { Name = "Kopieren" }).ClickAsync();

        await Assertions.Expect(card.Locator(".tok-copied [role=status]"))
            .ToHaveTextAsync("Kopieren ging nicht. Markiere den Schlüssel und kopiere ihn von Hand.");
        await Assertions.Expect(card.GetByRole(AriaRole.Textbox, new() { Name = "Zugriffsschlüssel" })).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Create_WithoutAName_IsRefusedHere_MarksTheField_AndSendsNothing()
    {
        var fake = FakeApiTokens.Sample();
        await using var session = await fake.OpenAsync(server);
        var card = CardOf(session.Page);
        var name = card.GetByRole(AriaRole.Textbox, new() { Name = "Name des Schlüssels" });

        await name.FillAsync("   ");
        await card.GetByRole(AriaRole.Button, new() { Name = "Neuen Schlüssel erstellen" }).ClickAsync();

        await Assertions.Expect(card.Locator(".live-region.form-error")).ToHaveTextAsync("Fehler: Bitte einen Namen mit höchstens 60 Zeichen angeben.");
        await Assertions.Expect(name).ToBeFocusedAsync();
        await Assertions.Expect(name).ToHaveAttributeAsync("aria-invalid", "true");
        Assert.Empty(fake.Calls);
    }

    [Theory]
    [InlineData(409, "Es gibt schon so viele Schlüssel, wie erlaubt sind. Widerrufe zuerst einen.")]
    [InlineData(400, "Bitte einen Namen mit höchstens 60 Zeichen angeben.")]
    public async Task Create_RefusedByTheServer_SaysWhy_AndShowsNoKey(int status, string text)
    {
        var fake = FakeApiTokens.Sample();
        fake.CreateStatus = status;
        await using var session = await fake.OpenAsync(server);
        var card = CardOf(session.Page);

        await CreateAsync(card, "Flur");

        await Assertions.Expect(card.Locator(".live-region.form-error")).ToContainTextAsync(text);
        await Assertions.Expect(card.GetByRole(AriaRole.Textbox, new() { Name = "Zugriffsschlüssel" })).ToHaveCountAsync(0);
        await Assertions.Expect(card.GetByRole(AriaRole.Textbox, new() { Name = "Name des Schlüssels" })).ToBeFocusedAsync();
    }

    [Fact]
    public async Task TheKey_NeverReachesTheConsole()
    {
        await using var session = await new FakeApiTokens().OpenAsync(server);
        var messages = new List<string>();
        session.Page.Console += (_, message) => messages.Add(message.Text);
        var card = CardOf(session.Page);

        await CreateAsync(card, "Küche");
        await card.GetByRole(AriaRole.Button, new() { Name = "Kopieren" }).ClickAsync();
        await Assertions.Expect(card.Locator(".tok-copied [role=status]")).ToHaveTextAsync("Kopiert");

        Assert.DoesNotContain(messages, message => message.Contains(FakeApiTokens.Secret, StringComparison.Ordinal));
        Assert.DoesNotContain(session.Page.Url, FakeApiTokens.Secret, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Create_WhenTheReloadOfTheListFails_TheKeyIsStillShown()
    {
        var fake = new FakeApiTokens { FailListAfterCreate = true };
        await using var session = await fake.OpenAsync(server);
        var card = CardOf(session.Page);

        await CreateAsync(card, "Küche");

        await Assertions.Expect(card.GetByRole(AriaRole.Textbox, new() { Name = "Zugriffsschlüssel" })).ToHaveValueAsync(FakeApiTokens.Secret);
        await Assertions.Expect(card.Locator(".nmp-notice-error")).ToContainTextAsync("Die Zugriffsschlüssel konnten nicht geladen werden");
    }

    private static async Task CreateAsync(ILocator card, string name)
    {
        await card.GetByRole(AriaRole.Textbox, new() { Name = "Name des Schlüssels" }).FillAsync(name);
        await card.GetByRole(AriaRole.Button, new() { Name = "Neuen Schlüssel erstellen" }).ClickAsync();
    }

    [Fact]
    public async Task Keyboard_TabGoesNameScopeSwitchCreate_AndEnterInTheNameCreates()
    {
        var fake = new FakeApiTokens();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var card = CardOf(page);
        var name = card.GetByRole(AriaRole.Textbox, new() { Name = "Name des Schlüssels" });

        await name.FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(Focused(page)).ToHaveAccessibleNameAsync("Lesen: Fristen und Übersicht lesen");
        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(Focused(page)).ToHaveAccessibleNameAsync("Auch meine privaten Fristen");
        await page.Keyboard.PressAsync("Space");
        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(Focused(page)).ToHaveTextAsync("Neuen Schlüssel erstellen");

        await name.FocusAsync();
        await page.Keyboard.TypeAsync("Tablet");
        await page.Keyboard.PressAsync("Enter");

        await Assertions.Expect(card.GetByRole(AriaRole.Group, new() { Name = "Neuer Zugriffsschlüssel" })).ToBeVisibleAsync();
        Assert.Equal("{\"name\":\"Tablet\",\"includePrivate\":true,\"scope\":\"Read\"}", fake.Bodies.Single());
    }
}
