using Microsoft.Playwright;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Contracts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Cancellation;

/// <summary>Prepare a cancellation (Stitch 22f, M6 track E) with the keyboard and by role, in both languages.</summary>
public sealed class CancellationPageTests(ServerFixture server)
{
    public static TheoryData<string> Cultures() => new(SupportedCultures.All);

    private static async Task<(FakeCancellation Fake, BrowserSession Session, Guid Id)> OpenAsync(
        ServerFixture server, global::NoMorePaper.Contracts.Contracts.PostalAddressDto? sender = null, string culture = SupportedCultures.German)
    {
        var contracts = FakeContracts.Sample();
        var id = contracts.Items[1].Contract.Id;
        var fake = new FakeCancellation(contracts, sender);
        return (fake, await fake.OpenAsync(server, $"/vertraege/{id}/kuendigung", culture), id);
    }

    [Fact]
    public async Task OpeningThePage_FocusesTheHeading_AndShowsTheKinds_TheDeadline_AndTheLetter()
    {
        var (_, session, id) = await OpenAsync(server, FakeCancellation.Sender);
        await using var _ = session;
        var page = session.Page;

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeFocusedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Kündigung vorbereiten");
        await Assertions.Expect(page.Locator(".kd-subtitle")).ToHaveTextAsync("Vattenfall · Vertragsnummer V-100");
        var kinds = page.GetByRole(AriaRole.Group, new() { Name = "Art der Kündigung" });
        await Assertions.Expect(kinds.GetByRole(AriaRole.Radio)).ToHaveCountAsync(3);
        await Assertions.Expect(kinds.GetByRole(AriaRole.Radio, new() { Name = "Ordentliche Kündigung" })).ToBeCheckedAsync();
        await Assertions.Expect(kinds).ToContainTextAsync("zum 31.12.2027, spätestens bis 19.11.2027");
        await Assertions.Expect(page.Locator("#kd-preview")).ToContainTextAsync("Anna Beispiel");
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Zurück" })).ToHaveAttributeAsync("href", $"vertraege/{id}");
        await Assertions.Expect(page.GetByText("keine Rechtsberatung")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("NoMorePaper versendet nichts")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#kd-name")).ToHaveValueAsync("Anna Beispiel");
        await Assertions.Expect(page.GetByText("Pflichtangabe fehlt")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task TheSidebar_MarksContractsAsTheCurrentPage()
    {
        var (_, session, _) = await OpenAsync(server, FakeCancellation.Sender);
        await using var _ = session;

        await Assertions.Expect(session.Page.GetByRole(AriaRole.Navigation, new() { Name = "Hauptnavigation" }).GetByRole(AriaRole.Link, new() { Name = "Verträge", Exact = true })).ToHaveAttributeAsync("aria-current", "page");
    }

    [Fact]
    public async Task AMissingMandatoryValue_IsMarkedInWords_AndCreatingSaysWhichAndFocusesIt()
    {
        var (fake, session, _) = await OpenAsync(server);
        await using var _ = session;
        var page = session.Page;
        var name = page.Locator("#kd-name");

        await Assertions.Expect(page.Locator("#kd-name-missing")).ToHaveTextAsync("Pflichtangabe fehlt");
        await Assertions.Expect(name).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(name).ToHaveAttributeAsync("aria-describedby", "kd-name-missing");
        await page.GetByRole(AriaRole.Button, new() { Name = "PDF erzeugen" }).ClickAsync();

        await Assertions.Expect(page.Locator("#main-content .live-region[role=alert]")).ToContainTextAsync("Bitte ergänzen Sie: Name, Straße und Hausnummer.");
        await Assertions.Expect(name).ToBeFocusedAsync();
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public async Task WithTheKeyboard_TheSenderIsFilledIn_TheKindIsChosen_AndThePdfIsMade()
    {
        var (fake, session, id) = await OpenAsync(server);
        await using var _ = session;
        var page = session.Page;
        await page.Locator("#kd-name").FocusAsync();

        await page.Keyboard.TypeAsync("Berta Muster");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.TypeAsync("Hauptstraße 5");
        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(page.Locator("#kd-preview")).ToContainTextAsync("Berta Muster\nHauptstraße 5");
        await Assertions.Expect(page.GetByText("Pflichtangabe fehlt")).ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Radio, new() { Name = "Ordentliche Kündigung" }).FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Assertions.Expect(page.GetByRole(AriaRole.Radio, new() { Name = "Sonderkündigung nach Preiserhöhung" })).ToBeCheckedAsync();
        await Assertions.Expect(page.Locator("#kd-preview")).ToContainTextAsync("Kündigung (PriceIncrease)");

        await page.Locator("#kd-create").FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Assertions.Expect(page.Locator("#main-content .live-region[role=status]").First).ToContainTextAsync("Das Schreiben wurde als PDF am Vertrag abgelegt");
        await Assertions.Expect(page.Locator("#kd-done-heading")).ToBeFocusedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Schreiben öffnen" })).ToHaveAttributeAsync("href", $"dokumente/{fake.DocumentId}");
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Zum Vertrag" })).ToHaveAttributeAsync("href", $"vertraege/{id}");
        Assert.Equal([$"POST /api/contracts/{id}/cancellation"], fake.Calls);
        Assert.Contains("\"kind\":\"PriceIncrease\"", fake.Bodies[0], StringComparison.Ordinal);
        Assert.Contains("\"name\":\"Berta Muster\"", fake.Bodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AChangeAfterwards_HidesTheDoneBox_AgainstAStaleLetter()
    {
        var (_, session, _) = await OpenAsync(server, FakeCancellation.Sender);
        await using var _ = session;
        var page = session.Page;
        await page.GetByRole(AriaRole.Button, new() { Name = "PDF erzeugen" }).ClickAsync();
        await Assertions.Expect(page.Locator("#kd-done-heading")).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Radio, new() { Name = "Kündigung wegen Umzug" }).CheckAsync();

        await Assertions.Expect(page.Locator("#kd-done-heading")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task ARefusedPdf_IsSaidInTheAlert_AndNoDoneBoxShows()
    {
        var (fake, session, _) = await OpenAsync(server, FakeCancellation.Sender);
        await using var _ = session;
        var page = session.Page;
        fake.ActionStatus = 409;

        await page.GetByRole(AriaRole.Button, new() { Name = "PDF erzeugen" }).ClickAsync();

        await Assertions.Expect(page.Locator("#main-content .live-region[role=alert]")).ToContainTextAsync("Das Schreiben konnte nicht am Vertrag abgelegt werden.");
        await Assertions.Expect(page.Locator("#kd-done-heading")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task ANonOwner_SeesWhyThereIsNoLetter()
    {
        var detail = FakeContracts.Sample().Items[1];
        var fake = new FakeCancellation(new FakeContracts(detail with { Contract = detail.Contract with { CanEdit = false } }));
        await using var session = await fake.OpenAsync(server, $"/vertraege/{detail.Contract.Id}/kuendigung");

        await Assertions.Expect(session.Page.GetByText("Nur die Besitzerin oder der Besitzer des Vertrags")).ToBeVisibleAsync();
        await Assertions.Expect(session.Page.GetByRole(AriaRole.Button, new() { Name = "PDF erzeugen" })).ToHaveCountAsync(0);
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public async Task InEnglish_ThePageIsTranslated_ButTheLetterStaysAsTheServerMadeIt()
    {
        var (_, session, _) = await OpenAsync(server, FakeCancellation.Sender, SupportedCultures.English);
        await using var _ = session;
        var page = session.Page;

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Prepare cancellation");
        await Assertions.Expect(page.GetByRole(AriaRole.Group, new() { Name = "Kind of cancellation" })).ToContainTextAsync("effective 12/31/2027, at the latest by 11/19/2027");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Create PDF" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("NoMorePaper sends nothing")).ToBeVisibleAsync();
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task ThePage_HasNoAxeViolations_WithMissingValues_AndWhenDone(string culture)
    {
        var (_, session, _) = await OpenAsync(server, culture: culture);
        await using var _ = session;
        var page = session.Page;
        await Assertions.Expect(page.Locator("#kd-name-missing")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(page);

        await page.Locator("#kd-name").FillAsync("Berta Muster");
        await page.Locator("#kd-street").FillAsync("Hauptstraße 5");
        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(page.Locator("#kd-name-missing")).ToHaveCountAsync(0);
        await page.Locator("#kd-create").ClickAsync();
        await Assertions.Expect(page.Locator("#kd-done-heading")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(page);
    }
}
