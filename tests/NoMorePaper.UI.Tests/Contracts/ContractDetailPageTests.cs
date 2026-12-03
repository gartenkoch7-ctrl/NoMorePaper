using Microsoft.Playwright;
using NoMorePaper.Contracts.Documents;
using NoMorePaper.UI.Tests.Hosting;
using Xunit;

namespace NoMorePaper.UI.Tests.Contracts;

/// <summary>One contract: facts, price, costs, documents and the actions (Stitch 22b, M6 track A).</summary>
public sealed class ContractDetailPageTests(ServerFixture server)
{
    private static ILocator Status(IPage page) => page.Locator("main .live-region").First;

    private static ILocator Section(IPage page, string heading) =>
        page.Locator("main section").Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true }) });

    private static async Task<(FakeContracts Fake, BrowserSession Session, Guid Id)> OpenAsync(ServerFixture server, int index = 1, string? culture = null)
    {
        var fake = FakeContracts.Sample();
        var id = fake.Items[index].Contract.Id;
        var session = culture is null ? await fake.OpenAsync(server, path: $"/vertraege/{id}") : await fake.OpenAsync(server, culture, $"/vertraege/{id}");
        return (fake, session, id);
    }

    [Fact]
    public async Task Detail_ShowsTheFacts_ThePrice_TheYears_AndTheDocuments()
    {
        var (_, session, id) = await OpenAsync(server);
        await using var _ = session;
        var page = session.Page;

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Vattenfall – Strom");
        await Assertions.Expect(page.Locator(".ct-title")).ToContainTextAsync("Aktiv");
        var facts = Section(page, "Eckdaten");
        await Assertions.Expect(facts).ToContainTextAsync("V-100");
        await Assertions.Expect(facts).ToContainTextAsync("Seit 01.01.2025, erste Laufzeit 12 Monate, danach verlängert um 12 Monate");
        await Assertions.Expect(facts).ToContainTextAsync("6 Wochen");
        await Assertions.Expect(facts).ToContainTextAsync("85,50 € pro Monat");
        await Assertions.Expect(facts).ToContainTextAsync("Spätestens 19.11.2027, der Vertrag endet dann am 31.12.2027");
        await Assertions.Expect(Section(page, "Preis aktuell")).ToContainTextAsync("31,2 ct/kWh");
        await Assertions.Expect(Section(page, "Preis aktuell")).ToContainTextAsync("14,50 €/Monat");
        var years = Section(page, "Verbrauch und Kosten");
        await Assertions.Expect(years.GetByRole(AriaRole.Row)).ToHaveCountAsync(3);
        await Assertions.Expect(years).ToContainTextAsync("3.650 kWh");
        await Assertions.Expect(years).ToContainTextAsync("1.300,00 € (geschätzt)");
        await Assertions.Expect(years.GetByRole(AriaRole.Link, new() { Name = "Verlauf ansehen" })).ToHaveAttributeAsync("href", $"vertraege/{id}/verlauf");
        await Assertions.Expect(Section(page, "Dokumente").GetByRole(AriaRole.Listitem)).ToContainTextAsync("Vertrag Vattenfall");
    }

    [Fact]
    public async Task OpeningTheContract_PutsFocusOnItsHeading()
    {
        var (_, session, _) = await OpenAsync(server);
        await using var _ = session;

        await Assertions.Expect(session.Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Actions_LinkToTheFixedRoutesOfTheOtherTracks_AndThePlaceholderSaysSo()
    {
        var (_, session, id) = await OpenAsync(server);
        await using var _ = session;
        var page = session.Page;
        var actions = Section(page, "Aktionen");

        await Assertions.Expect(actions.GetByRole(AriaRole.Link, new() { Name = "Messung erfassen" })).ToHaveAttributeAsync("href", $"vertraege/{id}/messung");
        await Assertions.Expect(actions.GetByRole(AriaRole.Link, new() { Name = "Kündigung vorbereiten" })).ToHaveAttributeAsync("href", $"vertraege/{id}/kuendigung");
        await actions.GetByRole(AriaRole.Button, new() { Name = "Tarife vergleichen" }).ClickAsync();
        await Assertions.Expect(Status(page)).ToHaveTextAsync("Diese Funktion kommt später.");
    }

    [Fact]
    public async Task ASuggestion_IsConfirmedOnItsPage_ThenOffersTheActions()
    {
        var (fake, session, id) = await OpenAsync(server, index: 0);
        await using var _ = session;
        var page = session.Page;
        await Assertions.Expect(page.GetByText("Dieser Vertrag ist ein Vorschlag aus der Erkennung")).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Bestätigen" }).ClickAsync();

        await Assertions.Expect(Status(page)).ToHaveTextAsync("Vertrag bestätigt.");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeFocusedAsync();
        await Assertions.Expect(page.GetByText("Dieser Vertrag ist ein Vorschlag aus der Erkennung")).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Messung erfassen" })).ToBeVisibleAsync();
        Assert.Equal([$"POST /api/contracts/{id}/confirm"], fake.Calls);
    }

    [Fact]
    public async Task ASuggestion_CanBeDiscarded_AndTheListOpens()
    {
        var (fake, session, id) = await OpenAsync(server, index: 0);
        await using var _ = session;
        var page = session.Page;

        await page.GetByRole(AriaRole.Button, new() { Name = "Verwerfen" }).ClickAsync();
        var question = page.GetByRole(AriaRole.Group, new() { Name = "Vorschlag verwerfen?" });
        await Assertions.Expect(question.GetByRole(AriaRole.Heading)).ToBeFocusedAsync();
        Assert.Empty(fake.Calls);
        await question.GetByRole(AriaRole.Button, new() { Name = "Verwerfen" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/vertraege$"));
        Assert.Equal([$"DELETE /api/contracts/{id}"], fake.Calls);
    }

    [Fact]
    public async Task Edit_OpensTheForm_ChecksTheFields_SavesAndReturnsToTheButton()
    {
        var (fake, session, id) = await OpenAsync(server);
        await using var _ = session;
        var page = session.Page;

        await page.GetByRole(AriaRole.Button, new() { Name = "Bearbeiten", Exact = true }).ClickAsync();
        var provider = page.GetByLabel("Anbieter", new() { Exact = true });
        await Assertions.Expect(provider).ToBeFocusedAsync();
        await Assertions.Expect(page.GetByLabel("Sparte", new() { Exact = true })).ToBeDisabledAsync();

        await provider.FillAsync(string.Empty);
        await page.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();
        await Assertions.Expect(page.Locator(".ct-field-error")).ToContainTextAsync("Bitte einen Anbieter mit 1 bis 100 Zeichen eintragen.");
        await Assertions.Expect(provider).ToBeFocusedAsync();
        await Assertions.Expect(provider).ToHaveAttributeAsync("aria-invalid", "true");
        Assert.Empty(fake.Calls);

        await provider.FillAsync("Vattenfall Neu");
        await page.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();

        await Assertions.Expect(Status(page)).ToHaveTextAsync("Änderungen gespeichert.");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Vattenfall Neu – Strom");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Bearbeiten", Exact = true })).ToBeFocusedAsync();
        Assert.Equal([$"PUT /api/contracts/{id}"], fake.Calls);
    }

    [Fact]
    public async Task End_AsksForTheLastDay_AndEndsTheContract()
    {
        var (fake, session, id) = await OpenAsync(server);
        await using var _ = session;
        var page = session.Page;

        await page.GetByRole(AriaRole.Button, new() { Name = "Vertrag beenden", Exact = true }).ClickAsync();
        var question = page.GetByRole(AriaRole.Group, new() { Name = "Vertrag beenden?" });
        await Assertions.Expect(page.GetByLabel("Letzter Tag")).ToBeFocusedAsync();
        await page.GetByLabel("Letzter Tag").FillAsync("2026-12-31");
        await question.GetByRole(AriaRole.Button, new() { Name = "Vertrag beenden" }).ClickAsync();

        await Assertions.Expect(Status(page)).ToHaveTextAsync("Vertrag beendet.");
        await Assertions.Expect(page.Locator(".ct-title")).ToContainTextAsync("Beendet");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Vertrag beenden", Exact = true })).ToHaveCountAsync(0);
        Assert.Equal([$"POST /api/contracts/{id}/end"], fake.Calls);
        Assert.Contains("2026-12-31", fake.Bodies.Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheCancellationDate_IsEnteredAsADeadline_Once()
    {
        var (fake, session, id) = await OpenAsync(server);
        await using var _ = session;
        var page = session.Page;

        await page.GetByRole(AriaRole.Button, new() { Name = "Als Frist eintragen" }).ClickAsync();

        await Assertions.Expect(Status(page)).ToHaveTextAsync("Frist „Kündigung“ eingetragen.");
        await Assertions.Expect(page.GetByText("Die Frist „Kündigung“ ist eingetragen.")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Als Frist eintragen" })).ToHaveCountAsync(0);
        Assert.Equal([$"POST /api/contracts/{id}/cancellation-deadline"], fake.Calls);
    }

    [Fact]
    public async Task Documents_AreAttachedFromThePicker_AndDetached_WithFocusStayingNearby()
    {
        var fake = FakeContracts.Sample();
        var other = Guid.NewGuid();
        fake.Candidates.Add(new DocumentSummaryDto(other, "Rechnung Strom", new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero), DocumentProcessingState.Done));
        var id = fake.Items[1].Contract.Id;
        await using var session = await fake.OpenAsync(server, path: $"/vertraege/{id}");
        var page = session.Page;
        var documents = Section(page, "Dokumente");

        await documents.GetByRole(AriaRole.Button, new() { Name = "Dokument verknüpfen" }).ClickAsync();
        await Assertions.Expect(documents.GetByLabel("Dokument", new() { Exact = true })).ToBeFocusedAsync();
        await documents.GetByLabel("Dokument", new() { Exact = true }).SelectOptionAsync(other.ToString());
        await documents.GetByRole(AriaRole.Button, new() { Name = "Verknüpfen", Exact = true }).ClickAsync();

        await Assertions.Expect(Status(page)).ToHaveTextAsync("Dokument verknüpft.");
        await Assertions.Expect(documents.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(2);
        await Assertions.Expect(documents.GetByRole(AriaRole.Button, new() { Name = "Dokument „Rechnung Strom“ vom Vertrag lösen" })).ToBeFocusedAsync();

        await documents.GetByRole(AriaRole.Button, new() { Name = "Dokument „Rechnung Strom“ vom Vertrag lösen" }).ClickAsync();
        await Assertions.Expect(Status(page)).ToHaveTextAsync("Dokument gelöst.");
        await Assertions.Expect(documents.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(1);
        await Assertions.Expect(documents.GetByRole(AriaRole.Button, new() { Name = "Dokument „Vertrag Vattenfall“ vom Vertrag lösen" })).ToBeFocusedAsync();
        Assert.Equal([$"POST /api/contracts/{id}/documents", $"DELETE /api/contracts/{id}/documents/{other}"], fake.Calls);
    }

    [Fact]
    public async Task ASharedContractOfSomebodyElse_OffersNoChange()
    {
        var fake = new FakeContracts(FakeContracts.Detail(FakeContracts.Contract("Fremd", canEdit: false)));
        await using var session = await fake.OpenAsync(server, path: $"/vertraege/{fake.Items[0].Contract.Id}");
        var page = session.Page;

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Fremd – Strom");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Bearbeiten", Exact = true })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Vertrag beenden", Exact = true })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Dokument verknüpfen" })).ToHaveCountAsync(0);
    }
}
