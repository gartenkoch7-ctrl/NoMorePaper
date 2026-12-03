using Microsoft.Playwright;
using NoMorePaper.UI.Tests.Hosting;
using Xunit;

namespace NoMorePaper.UI.Tests.Accounts;

/// <summary>Revoking an access key of the card "Home Assistant": the question in the row, focus, failures.</summary>
public sealed class ApiTokensRevokeTests(ServerFixture server)
{
    private static ILocator CardOf(IPage page) => page.Locator("section[aria-labelledby=tok-heading]");

    private static ILocator Focused(IPage page) => page.Locator(":focus");

    [Fact]
    public async Task Revoke_AsksInTheRow_CancelFirst_FocusOnTheQuestion_NothingSentUntilConfirmed()
    {
        var fake = FakeApiTokens.Sample();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var card = CardOf(page);

        await card.GetByRole(AriaRole.Button, new() { Name = "Wohnzimmer-Tablet" }).ClickAsync();

        var ask = card.GetByRole(AriaRole.Group, new() { Name = "Schlüssel „Wohnzimmer-Tablet“ widerrufen?" });
        await Assertions.Expect(ask).ToBeVisibleAsync();
        await Assertions.Expect(ask.GetByRole(AriaRole.Heading, new() { Level = 3 })).ToBeFocusedAsync();
        await Assertions.Expect(ask).ToContainTextAsync("Home Assistant verliert sofort den Zugriff.");
        await Assertions.Expect(ask.GetByRole(AriaRole.Button)).ToHaveTextAsync(["Abbrechen", "Widerrufen"]);
        Assert.Empty(fake.Calls);

        await ask.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" }).ClickAsync();

        await Assertions.Expect(ask).ToHaveCountAsync(0);
        await Assertions.Expect(card.GetByRole(AriaRole.Button, new() { Name = "Wohnzimmer-Tablet" })).ToBeFocusedAsync();
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public async Task Revoke_WithTheKeyboard_EscapeCancels_EnterOnConfirmRevokes_FocusMovesToTheNextKey()
    {
        var fake = FakeApiTokens.Sample();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var card = CardOf(page);
        var first = card.GetByRole(AriaRole.Button, new() { Name = "Wohnzimmer-Tablet" });

        await first.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Assertions.Expect(card.GetByRole(AriaRole.Group, new() { Name = "Schlüssel „Wohnzimmer-Tablet“ widerrufen?" })).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(first).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(Focused(page)).ToHaveTextAsync("Abbrechen");
        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(Focused(page)).ToHaveTextAsync("Widerrufen");
        await page.Keyboard.PressAsync("Enter");

        await Assertions.Expect(card.GetByRole(AriaRole.Rowheader)).ToHaveTextAsync(["Home Assistant Küche"]);
        await Assertions.Expect(card.GetByRole(AriaRole.Button, new() { Name = "Home Assistant Küche" })).ToBeFocusedAsync();
        await Assertions.Expect(card.Locator("[role=status]").First).ToHaveTextAsync("Zugriffsschlüssel widerrufen.");
        Assert.StartsWith("DELETE /api/account/api-tokens/", Assert.Single(fake.Calls), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RevokingTheLastKey_PutsFocusOnTheNameField()
    {
        await using var session = await new FakeApiTokens(FakeApiTokens.Token("Einzige")).OpenAsync(server);
        var card = CardOf(session.Page);

        await card.GetByRole(AriaRole.Button, new() { Name = "Einzige" }).ClickAsync();
        await card.GetByRole(AriaRole.Group).GetByRole(AriaRole.Button, new() { Name = "Widerrufen", Exact = true }).ClickAsync();

        await Assertions.Expect(card.GetByText("Noch keine Zugriffsschlüssel.")).ToBeVisibleAsync();
        await Assertions.Expect(card.GetByRole(AriaRole.Textbox, new() { Name = "Name des Schlüssels" })).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Revoke_Failed_IsAnnounced_AndFocusGoesBackToTheButton()
    {
        var fake = FakeApiTokens.Sample();
        fake.RevokeStatus = 500;
        await using var session = await fake.OpenAsync(server);
        var card = CardOf(session.Page);

        await card.GetByRole(AriaRole.Button, new() { Name = "Wohnzimmer-Tablet" }).ClickAsync();
        await card.GetByRole(AriaRole.Group).GetByRole(AriaRole.Button, new() { Name = "Widerrufen", Exact = true }).ClickAsync();

        await Assertions.Expect(card.Locator(".live-region.form-error")).ToContainTextAsync("Fehler:");
        await Assertions.Expect(card.GetByRole(AriaRole.Rowheader)).ToHaveCountAsync(2);
        await Assertions.Expect(card.GetByRole(AriaRole.Button, new() { Name = "Wohnzimmer-Tablet" })).ToBeFocusedAsync();
    }

    [Fact]
    public async Task AskingToRevoke_ClosesTheOneTimeKey_SoQuestionAndKeyAreNeverShownTogether()
    {
        await using var session = await FakeApiTokens.Sample().OpenAsync(server);
        var card = CardOf(session.Page);
        await card.GetByRole(AriaRole.Textbox, new() { Name = "Name des Schlüssels" }).FillAsync("Flur");
        await card.GetByRole(AriaRole.Button, new() { Name = "Neuen Schlüssel erstellen" }).ClickAsync();
        await Assertions.Expect(card.GetByRole(AriaRole.Group, new() { Name = "Neuer Zugriffsschlüssel" })).ToBeVisibleAsync();

        await card.GetByRole(AriaRole.Button, new() { Name = "Wohnzimmer-Tablet" }).ClickAsync();

        await Assertions.Expect(card.GetByRole(AriaRole.Group, new() { Name = "Schlüssel „Wohnzimmer-Tablet“ widerrufen?" })).ToBeVisibleAsync();
        await Assertions.Expect(card.GetByRole(AriaRole.Group, new() { Name = "Neuer Zugriffsschlüssel" })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task CancellingTheQuestion_BringsTheOneTimeKeyBack()
    {
        await using var session = await FakeApiTokens.Sample().OpenAsync(server);
        var card = CardOf(session.Page);
        await card.GetByRole(AriaRole.Textbox, new() { Name = "Name des Schlüssels" }).FillAsync("Flur");
        await card.GetByRole(AriaRole.Button, new() { Name = "Neuen Schlüssel erstellen" }).ClickAsync();
        await Assertions.Expect(card.GetByRole(AriaRole.Textbox, new() { Name = "Zugriffsschlüssel" })).ToBeVisibleAsync();

        await card.GetByRole(AriaRole.Button, new() { Name = "Wohnzimmer-Tablet" }).ClickAsync();
        await card.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" }).ClickAsync();

        await Assertions.Expect(card.GetByRole(AriaRole.Textbox, new() { Name = "Zugriffsschlüssel" })).ToHaveValueAsync(FakeApiTokens.Secret);
    }

    [Fact]
    public async Task RevokingAnotherKey_BringsTheOneTimeKeyBack()
    {
        await using var session = await FakeApiTokens.Sample().OpenAsync(server);
        var card = CardOf(session.Page);
        await card.GetByRole(AriaRole.Textbox, new() { Name = "Name des Schlüssels" }).FillAsync("Flur");
        await card.GetByRole(AriaRole.Button, new() { Name = "Neuen Schlüssel erstellen" }).ClickAsync();
        await Assertions.Expect(card.GetByRole(AriaRole.Textbox, new() { Name = "Zugriffsschlüssel" })).ToBeVisibleAsync();

        await card.GetByRole(AriaRole.Button, new() { Name = "Wohnzimmer-Tablet" }).ClickAsync();
        await card.GetByRole(AriaRole.Group).GetByRole(AriaRole.Button, new() { Name = "Widerrufen", Exact = true }).ClickAsync();

        await Assertions.Expect(card.GetByRole(AriaRole.Textbox, new() { Name = "Zugriffsschlüssel" })).ToHaveValueAsync(FakeApiTokens.Secret);
    }

    [Fact]
    public async Task RevokingTheNewKeyItself_DiscardsTheOneTimeKey()
    {
        await using var session = await FakeApiTokens.Sample().OpenAsync(server);
        var card = CardOf(session.Page);
        await card.GetByRole(AriaRole.Textbox, new() { Name = "Name des Schlüssels" }).FillAsync("Flur");
        await card.GetByRole(AriaRole.Button, new() { Name = "Neuen Schlüssel erstellen" }).ClickAsync();
        await Assertions.Expect(card.GetByRole(AriaRole.Textbox, new() { Name = "Zugriffsschlüssel" })).ToBeVisibleAsync();

        await card.GetByRole(AriaRole.Button, new() { Name = "Flur" }).ClickAsync();
        await card.GetByRole(AriaRole.Group).GetByRole(AriaRole.Button, new() { Name = "Widerrufen", Exact = true }).ClickAsync();

        await Assertions.Expect(card.GetByRole(AriaRole.Textbox, new() { Name = "Zugriffsschlüssel" })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Revoke_OfAKeyThatIsGoneAlready_FailsLoudly_AndTheListIsReloaded()
    {
        var fake = FakeApiTokens.Sample();
        fake.RevokeStatus = 404;
        await using var session = await fake.OpenAsync(server);
        var card = CardOf(session.Page);
        var gone = fake.Items[0];

        await card.GetByRole(AriaRole.Button, new() { Name = "Wohnzimmer-Tablet" }).ClickAsync();
        fake.Remove(gone.Id);
        await card.GetByRole(AriaRole.Group).GetByRole(AriaRole.Button, new() { Name = "Widerrufen", Exact = true }).ClickAsync();

        await Assertions.Expect(card.Locator(".live-region.form-error")).ToContainTextAsync("Fehler:");
        await Assertions.Expect(card.GetByRole(AriaRole.Rowheader)).ToHaveTextAsync(["Home Assistant Küche"]);
    }
}
