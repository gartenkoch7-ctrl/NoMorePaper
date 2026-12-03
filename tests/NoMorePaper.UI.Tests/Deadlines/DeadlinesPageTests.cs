using Microsoft.Playwright;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.UI.Tests.Hosting;
using Xunit;

namespace NoMorePaper.UI.Tests.Deadlines;

/// <summary>The deadlines page: groups, entries, actions, states (Stitch 17, M5 P1d).</summary>
public sealed class DeadlinesPageTests(ServerFixture server)
{
    private static ILocator Status(IPage page) => page.Locator("main .live-region").First;

    private static ILocator Error(IPage page) => page.Locator("main .live-region.form-error");

    private static ILocator Entry(IPage page, string date) =>
        page.GetByRole(AriaRole.Article).Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = date, Exact = true }) });

    private static ILocator Heading(IPage page, string name) => page.GetByRole(AriaRole.Heading, new() { Name = name, Exact = true });

    [Fact]
    public async Task List_ShowsTheSummary_TheGroupsWithCounts_AndEachEntryInWords()
    {
        await using var session = await FakeDeadlines.Sample().OpenAsync(server);
        var page = session.Page;

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Fristen");
        await Assertions.Expect(page.Locator("main").GetByRole(AriaRole.Link, new() { Name = "Fristen-Einstellungen", Exact = true })).ToHaveAttributeAsync("href", "fristen/einstellungen");
        await Assertions.Expect(page.Locator(".dl-summary")).ToHaveTextAsync("1 neu erkannt, 1 überfällig, 4 offen");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 2 }))
            .ToHaveTextAsync(["Neu erkannt (1)", "Überfällig (1)", "Diese Woche (2)", "Später (2)"]);
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "Diese Woche (2)" }).GetByRole(AriaRole.Heading, new() { Level = 3 }))
            .ToHaveTextAsync(["Mittwoch, 16. Dezember 2026", "Donnerstag, 17. Dezember 2026"]);

        var first = Entry(page, "Dienstag, 15. Dezember 2026");
        await Assertions.Expect(first).ToContainTextAsync("Zahlung: Stadtwerke, 84,20 €");
        await Assertions.Expect(first).ToContainTextAsync("Art: Zahlung");
        await Assertions.Expect(first).ToContainTextAsync("Automatisch erkannt");
        await Assertions.Expect(first).ToContainTextAsync("Im Kalender");
        await Assertions.Expect(first.GetByRole(AriaRole.Link, new() { Name = "Rechnung Dezember öffnen" })).ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex("^dokumente/[0-9a-f-]{36}$"));
        await Assertions.Expect(first.GetByRole(AriaRole.Group, new() { Name = "Aktionen für Zahlung: Stadtwerke, 84,20 €, Dienstag, 15. Dezember 2026" }).GetByRole(AriaRole.Button))
            .ToHaveTextAsync(["Bestätigen", "Verwerfen", "Erledigt", "Bearbeiten"]);

        var overdue = Entry(page, "Freitag, 11. Dezember 2026");
        await Assertions.Expect(overdue).ToContainTextAsync("Widerspruch: Finanzamt, Einkommensteuer-Bescheid");
        await Assertions.Expect(overdue).ToContainTextAsync("Überfällig seit 3 Tagen");
        await Assertions.Expect(overdue.GetByRole(AriaRole.Button)).ToHaveTextAsync(["Verwerfen", "Erledigt", "Bearbeiten"]);
        await Assertions.Expect(Entry(page, "Mittwoch, 16. Dezember 2026")).ToContainTextAsync("Termin: Zahnarzt, 10:30");
        await Assertions.Expect(page.GetByRole(AriaRole.Article)).ToHaveCountAsync(6);
    }

    [Fact]
    public async Task Confirm_CallsTheApi_SaysSo_AndFocusesTheNextGroupWhenItsGroupEmptied()
    {
        var fake = FakeDeadlines.Sample();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var id = fake.Items[0].Id;

        await page.GetByRole(AriaRole.Button, new() { Name = "Bestätigen" }).ClickAsync();

        await Assertions.Expect(Status(page)).ToHaveTextAsync("Frist bestätigt.");
        await Assertions.Expect(Heading(page, "Überfällig (1)")).ToBeFocusedAsync();
        await Assertions.Expect(Heading(page, "Diese Woche (3)")).ToBeVisibleAsync();
        Assert.Equal([$"POST /api/deadlines/{id}/confirm"], fake.Calls);
    }

    [Fact]
    public async Task Done_FocusesTheEntryNowInItsPlace_AndTheSwitchShowsTheDoneOnes()
    {
        var fake = FakeDeadlines.Sample();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var toggle = page.GetByRole(AriaRole.Button, new() { Name = "Erledigte zeigen (1)" });
        await Assertions.Expect(toggle).ToHaveAttributeAsync("aria-expanded", "false");

        await Entry(page, "Mittwoch, 16. Dezember 2026").GetByRole(AriaRole.Button, new() { Name = "Erledigt" }).ClickAsync();

        await Assertions.Expect(Status(page)).ToHaveTextAsync("Frist erledigt.");
        await Assertions.Expect(Heading(page, "Donnerstag, 17. Dezember 2026")).ToBeFocusedAsync();
        var shown = page.GetByRole(AriaRole.Button, new() { Name = "Erledigte zeigen (2)" });
        await shown.ClickAsync();

        var hide = page.GetByRole(AriaRole.Button, new() { Name = "Erledigte verbergen" });
        await Assertions.Expect(hide).ToHaveAttributeAsync("aria-expanded", "true");
        await Assertions.Expect(hide).ToBeFocusedAsync();
        var done = page.GetByRole(AriaRole.Region, new() { Name = "Erledigt (2)" });
        await Assertions.Expect(done.GetByRole(AriaRole.Article)).ToHaveCountAsync(2);
        await Assertions.Expect(done.GetByRole(AriaRole.Article).First).ToContainTextAsync("Erledigt");
        await Assertions.Expect(done.GetByRole(AriaRole.Button)).ToHaveTextAsync(["Wieder öffnen", "Wieder öffnen"]);

        await done.GetByRole(AriaRole.Button).Last.ClickAsync();
        await Assertions.Expect(Status(page)).ToHaveTextAsync("Frist wieder geöffnet.");
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "Erledigt (1)" }).GetByRole(AriaRole.Heading, new() { Level = 3 })).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Dismiss_AsksInTheEntry_EscapeReturnsToTheButton_ConfirmDismisses()
    {
        var fake = FakeDeadlines.Sample();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var entry = Entry(page, "Freitag, 11. Dezember 2026");
        var dismiss = entry.GetByRole(AriaRole.Button, new() { Name = "Verwerfen" });

        await dismiss.ClickAsync();
        var question = entry.GetByRole(AriaRole.Group, new() { Name = "Frist verwerfen?" });
        await Assertions.Expect(question.GetByRole(AriaRole.Heading)).ToBeFocusedAsync();
        await Assertions.Expect(question).ToContainTextAsync("Die Frist wird nicht mehr angezeigt. Das Dokument bleibt.");
        await Assertions.Expect(question.GetByRole(AriaRole.Button)).ToHaveTextAsync(["Abbrechen", "Verwerfen"]);
        Assert.DoesNotContain("button-primary", await question.GetByRole(AriaRole.Button).Last.GetAttributeAsync("class"), StringComparison.Ordinal);

        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(question).ToHaveCountAsync(0);
        await Assertions.Expect(dismiss.First).ToBeFocusedAsync();
        Assert.Empty(fake.Calls);

        await dismiss.First.ClickAsync();
        await question.GetByRole(AriaRole.Button, new() { Name = "Verwerfen" }).ClickAsync();

        await Assertions.Expect(Status(page)).ToHaveTextAsync("Frist verworfen.");
        await Assertions.Expect(Heading(page, "Diese Woche (2)")).ToBeFocusedAsync();
        await Assertions.Expect(Heading(page, "Überfällig (1)")).ToHaveCountAsync(0);
        Assert.Equal([$"POST /api/deadlines/{fake.Items[1].Id}/dismiss"], fake.Calls);
    }

    [Fact]
    public async Task Conflict_LoadsAgain_AndSaysWhy()
    {
        var fake = FakeDeadlines.Sample();
        fake.ActionStatus = 409;
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await page.GetByRole(AriaRole.Button, new() { Name = "Bestätigen" }).ClickAsync();

        await Assertions.Expect(Error(page)).ToHaveTextAsync("Fehler: Die Frist hat sich inzwischen geändert. Die Liste wurde neu geladen.");
        await Assertions.Expect(Heading(page, "Dienstag, 15. Dezember 2026")).ToBeFocusedAsync();
    }

    [Fact]
    public async Task ReadOnly_ShowsNoButtons()
    {
        var entry = FakeDeadlines.Entry("Mietvertrag", new(2026, 12, 18), canEdit: false);
        await using var session = await new FakeDeadlines(entry).OpenAsync(server);
        var page = session.Page;

        await Assertions.Expect(page.GetByRole(AriaRole.Article)).ToHaveCountAsync(1);
        await Assertions.Expect(page.GetByRole(AriaRole.Article).GetByRole(AriaRole.Button)).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Mietvertrag öffnen" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Empty_SaysSo_AndOffersTheDoneOnes()
    {
        var done = FakeDeadlines.Entry("Rechnung", new(2026, 12, 1), state: DeadlineStateDto.Done);
        await using var session = await new FakeDeadlines(done).OpenAsync(server);
        var page = session.Page;

        await Assertions.Expect(page.Locator(".dl-empty")).ToHaveTextAsync("Keine offenen Fristen.");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Erledigte zeigen (1)" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task LoadError_OffersRetry_ThenShowsTheList()
    {
        var fake = FakeDeadlines.Sample();
        fake.ListStatus = 500;
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await Assertions.Expect(page.Locator(".nmp-notice-error")).ToContainTextAsync("Fristen konnten nicht geladen werden");
        fake.ListStatus = 200;
        await page.GetByRole(AriaRole.Button, new() { Name = "Erneut versuchen" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeFocusedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Article)).ToHaveCountAsync(6);
    }

    [Fact]
    public async Task EnglishTexts_AreUsed()
    {
        await using var session = await FakeDeadlines.Sample().OpenAsync(server, "en");
        var page = session.Page;

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Deadlines");
        await Assertions.Expect(Heading(page, "Tuesday, December 15, 2026")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".dl-summary")).ToHaveTextAsync("1 newly recognized, 1 overdue, 4 open");
        await Assertions.Expect(page.GetByText("Overdue for 3 days")).ToBeVisibleAsync();
    }
}
