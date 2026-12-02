using Microsoft.Playwright;
using NoMorePaper.UI.Tests.Hosting;
using Xunit;

namespace NoMorePaper.UI.Tests.Deadlines;

/// <summary>The deadlines page with the keyboard only: tab order, editing in the entry, Enter and Escape.</summary>
public sealed class DeadlinesKeyboardTests(ServerFixture server)
{
    private static ILocator Entry(IPage page, string date) =>
        page.GetByRole(AriaRole.Article).Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = date, Exact = true }) });

    private static ILocator Focused(IPage page) => page.Locator(":focus");

    [Fact]
    public async Task Tab_GoesFromTheDocumentLinkThroughTheButtonsInReadingOrder()
    {
        await using var session = await FakeDeadlines.Sample().OpenAsync(server);
        var page = session.Page;
        var entry = Entry(page, "Dienstag, 15. Dezember 2026");

        await entry.GetByRole(AriaRole.Link).FocusAsync();
        foreach (var name in new[] { "Bestätigen", "Verwerfen", "Erledigt", "Bearbeiten" })
        {
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(Focused(page)).ToHaveTextAsync(name);
        }

        await page.Keyboard.PressAsync("Tab");
        await Assertions.Expect(Focused(page)).ToHaveTextAsync("Steuerbescheid öffnen");
    }

    [Fact]
    public async Task Edit_OpensInTheEntry_WithTheKind_TimeOnlyForAnAppointment_EscapeReturnsToTheButton()
    {
        await using var session = await FakeDeadlines.Sample().OpenAsync(server);
        var page = session.Page;
        var entry = Entry(page, "Dienstag, 15. Dezember 2026");

        await entry.GetByRole(AriaRole.Button, new() { Name = "Bearbeiten" }).ClickAsync();

        var kind = entry.GetByRole(AriaRole.Combobox, new() { Name = "Art" });
        await Assertions.Expect(kind).ToBeFocusedAsync();
        await Assertions.Expect(kind).ToHaveValueAsync("Payment");
        await Assertions.Expect(entry.GetByLabel("Datum")).ToHaveValueAsync("2026-12-15");
        await Assertions.Expect(entry.GetByLabel("Uhrzeit")).ToHaveCountAsync(0);
        await Assertions.Expect(entry.GetByRole(AriaRole.Form, new() { Name = "Bearbeiten" })).ToBeVisibleAsync();
        await Assertions.Expect(entry.GetByRole(AriaRole.Button, new() { Name = "Bestätigen" })).ToHaveCountAsync(0);

        await kind.SelectOptionAsync("Appointment");
        await Assertions.Expect(entry.GetByLabel("Uhrzeit")).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(entry.GetByRole(AriaRole.Form)).ToHaveCountAsync(0);
        await Assertions.Expect(entry.GetByRole(AriaRole.Button, new() { Name = "Bearbeiten" })).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Edit_EnterSaves_SendsTheChange_AndFocusFollowsTheEntry()
    {
        var fake = FakeDeadlines.Sample();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var entry = Entry(page, "Donnerstag, 17. Dezember 2026");
        var id = fake.Items[3].Id;

        await entry.GetByRole(AriaRole.Button, new() { Name = "Bearbeiten" }).ClickAsync();
        await entry.GetByLabel("Datum").FillAsync("2027-01-08");
        await entry.GetByLabel("Beschreibung").FillAsync("  Belege einreichen ");
        await page.Keyboard.PressAsync("Enter");

        await Assertions.Expect(page.Locator("main .live-region").First).ToHaveTextAsync("Frist gespeichert.");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Freitag, 8. Januar 2027", Exact = true })).ToBeFocusedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Später (3)" })).ToBeVisibleAsync();
        Assert.Equal([$"PUT /api/deadlines/{id}"], fake.Calls);
        Assert.Contains("\"dueDate\":\"2027-01-08\"", fake.Bodies[0], StringComparison.Ordinal);
        Assert.Contains("\"what\":\"Belege einreichen\"", fake.Bodies[0], StringComparison.Ordinal);
        Assert.Contains("\"dueTime\":null", fake.Bodies[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Edit_AppointmentTime_IsSent()
    {
        var fake = FakeDeadlines.Sample();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var entry = Entry(page, "Mittwoch, 16. Dezember 2026");

        await entry.GetByRole(AriaRole.Button, new() { Name = "Bearbeiten" }).ClickAsync();
        await Assertions.Expect(entry.GetByLabel("Uhrzeit")).ToHaveValueAsync("10:30");
        await entry.GetByLabel("Uhrzeit").FillAsync("14:15");
        await entry.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();

        await Assertions.Expect(page.Locator("main .live-region").First).ToHaveTextAsync("Frist gespeichert.");
        Assert.Equal("{\"kind\":\"Appointment\",\"dueDate\":\"2026-12-16\",\"dueTime\":\"14:15:00\",\"what\":null}", fake.Bodies[0]);
        await Assertions.Expect(Entry(page, "Mittwoch, 16. Dezember 2026")).ToContainTextAsync("Termin: Zahnarzt, 14:15");
    }

    [Fact]
    public async Task Edit_WithoutADate_SaysSoAtTheField_AndSendsNothing()
    {
        var fake = FakeDeadlines.Sample();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var entry = Entry(page, "Dienstag, 15. Dezember 2026");

        await entry.GetByRole(AriaRole.Button, new() { Name = "Bearbeiten" }).ClickAsync();
        var date = entry.GetByLabel("Datum");
        await date.FillAsync(string.Empty);
        await entry.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();

        await Assertions.Expect(date).ToBeFocusedAsync();
        await Assertions.Expect(date).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(date).ToHaveAccessibleDescriptionAsync("Bitte ein Datum angeben.");
        Assert.Empty(fake.Calls);

        await date.FillAsync("2026-12-22");
        await Assertions.Expect(date).Not.ToHaveAttributeAsync("aria-invalid", "true");
    }

    [Fact]
    public async Task Edit_Refused_KeepsTheFormWithWhatWasTyped_AndFocusOnSave()
    {
        var fake = FakeDeadlines.Sample();
        fake.ActionStatus = 500;
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var entry = Entry(page, "Donnerstag, 17. Dezember 2026");

        await entry.GetByRole(AriaRole.Button, new() { Name = "Bearbeiten" }).ClickAsync();
        await entry.GetByLabel("Beschreibung").FillAsync("Belege einreichen");
        await entry.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();

        await Assertions.Expect(page.Locator("main .live-region.form-error")).Not.ToBeEmptyAsync();
        await Assertions.Expect(entry.GetByRole(AriaRole.Button, new() { Name = "Speichern" })).ToBeFocusedAsync();
        await Assertions.Expect(entry.GetByLabel("Beschreibung")).ToHaveValueAsync("Belege einreichen");
    }

    [Fact]
    public async Task ActionOnAnotherEntry_KeepsAnOpenForm()
    {
        var fake = FakeDeadlines.Sample();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var edited = Entry(page, "Donnerstag, 17. Dezember 2026");

        await edited.GetByRole(AriaRole.Button, new() { Name = "Bearbeiten" }).ClickAsync();
        await edited.GetByLabel("Beschreibung").FillAsync("Belege einreichen");
        await Entry(page, "Dienstag, 15. Dezember 2026").GetByRole(AriaRole.Button, new() { Name = "Bestätigen" }).ClickAsync();

        await Assertions.Expect(page.Locator("main .live-region").First).ToHaveTextAsync("Frist bestätigt.");
        await Assertions.Expect(edited.GetByLabel("Beschreibung")).ToHaveValueAsync("Belege einreichen");
    }
}
