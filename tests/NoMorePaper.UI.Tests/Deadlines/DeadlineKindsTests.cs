using Microsoft.Playwright;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.UI.Tests.Hosting;
using Xunit;

namespace NoMorePaper.UI.Tests.Deadlines;

/// <summary>"Fristarten" on the deadline settings page (Stitch 18, M5 P1d).</summary>
public sealed class DeadlineKindsTests(ServerFixture server)
{
    private const string Path = "/fristen/einstellungen";

    private static ILocator Section(IPage page) => page.GetByRole(AriaRole.Region, new() { Name = "Fristarten" });

    [Fact]
    public async Task Table_HasCaptionHeadersAndAFieldPerKind_NamedWithTheKind()
    {
        await using var session = await new FakeDeadlines().OpenAsync(server, path: Path);
        var page = session.Page;
        var section = Section(page);

        await Assertions.Expect(section.GetByRole(AriaRole.Table, new() { Name = "Regeln für erkannte Fristarten" })).ToBeVisibleAsync();
        await Assertions.Expect(section.GetByRole(AriaRole.Columnheader)).ToHaveTextAsync(["Art", "Übernahme", "Vorlauf (Tage)"]);
        await Assertions.Expect(section.GetByRole(AriaRole.Rowheader))
            .ToHaveTextAsync(["Zahlung", "Kündigung", "Termin", "Ablauf", "Widerspruch", "Einreichen", "Sonstige"]);
        await Assertions.Expect(section.GetByRole(AriaRole.Combobox, new() { Name = "Zahlung: Übernahme" })).ToHaveValueAsync("Automatic");
        await Assertions.Expect(section.GetByRole(AriaRole.Combobox, new() { Name = "Sonstige: Übernahme" })).ToHaveValueAsync("Never");
        await Assertions.Expect(section.GetByRole(AriaRole.Spinbutton, new() { Name = "Ablauf: Vorlauf (Tage)" })).ToHaveValueAsync("30");
        await Assertions.Expect(section.GetByRole(AriaRole.Combobox, new() { Name = "Zahlung: Übernahme" }).Locator("option"))
            .ToHaveTextAsync(["Automatisch", "Nach Bestätigung", "Nie"]);
        var labelWidth = await section.Locator(".dl-cell-label").First.EvaluateAsync<double>("label => label.getBoundingClientRect().width");
        Assert.True(labelWidth <= 1, "Beside the column headers the field labels are for screen readers only.");
    }

    [Fact]
    public async Task Save_SendsEveryKind_SaysSaved_AndAChangeTakesItBack()
    {
        var fake = new FakeDeadlines();
        await using var session = await fake.OpenAsync(server, path: Path);
        var page = session.Page;
        var section = Section(page);

        await section.GetByRole(AriaRole.Combobox, new() { Name = "Ablauf: Übernahme" }).SelectOptionAsync("Automatic");
        await section.GetByRole(AriaRole.Spinbutton, new() { Name = "Zahlung: Vorlauf (Tage)" }).FillAsync("5");
        await section.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();

        var saved = section.Locator(".dl-kinds-saved [role=status]");
        await Assertions.Expect(saved).ToHaveTextAsync("Gespeichert");
        Assert.Equal(["PUT /api/account/deadline-kinds"], fake.Calls);
        Assert.Equal(7, fake.Kinds.Count);
        Assert.Contains(new DeadlineKindSettingDto(DeadlineKindDto.Payment, DeadlineAdoptionDto.Automatic, 5), fake.Kinds);
        Assert.Contains(new DeadlineKindSettingDto(DeadlineKindDto.Expiry, DeadlineAdoptionDto.Automatic, 30), fake.Kinds);

        await section.GetByRole(AriaRole.Spinbutton, new() { Name = "Zahlung: Vorlauf (Tage)" }).FillAsync("6");
        await Assertions.Expect(saved).ToHaveTextAsync(string.Empty);
    }

    [Fact]
    public async Task LeadOutOfRange_IsMarked_FocusGoesThere_AndNothingIsSent()
    {
        var fake = new FakeDeadlines();
        await using var session = await fake.OpenAsync(server, path: Path);
        var page = session.Page;
        var section = Section(page);
        var lead = section.GetByRole(AriaRole.Spinbutton, new() { Name = "Termin: Vorlauf (Tage)" });

        await lead.FillAsync("91");
        await section.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();

        await Assertions.Expect(section.Locator(".live-region.form-error")).ToHaveTextAsync("Fehler: Der Vorlauf liegt zwischen 0 und 90 Tagen.");
        await Assertions.Expect(lead).ToBeFocusedAsync();
        await Assertions.Expect(lead).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(lead).ToHaveAccessibleDescriptionAsync("Der Vorlauf liegt zwischen 0 und 90 Tagen.");
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public async Task SaveRefused_SaysSo()
    {
        var fake = new FakeDeadlines { KindsSaveStatus = 400 };
        await using var session = await fake.OpenAsync(server, path: Path);
        var section = Section(session.Page);

        await section.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();

        await Assertions.Expect(section.Locator(".live-region.form-error")).ToHaveTextAsync("Fehler: Die Angaben wurden nicht angenommen.");
        await Assertions.Expect(section.Locator(".dl-kinds-saved [role=status]")).ToHaveTextAsync(string.Empty);
    }

    [Fact]
    public async Task LoadError_OffersRetry()
    {
        var fake = new FakeDeadlines { KindsStatus = 500 };
        await using var session = await fake.OpenAsync(server, path: Path);
        var page = session.Page;

        await Assertions.Expect(Section(page).Locator(".nmp-notice-error")).ToContainTextAsync("Die Einstellungen konnten nicht geladen werden");
        fake.KindsStatus = 200;
        await page.GetByRole(AriaRole.Button, new() { Name = "Erneut versuchen" }).ClickAsync();

        await Assertions.Expect(Section(page).GetByRole(AriaRole.Combobox, new() { Name = "Zahlung: Übernahme" })).ToBeFocusedAsync();
    }

    [Fact]
    public async Task NarrowScreen_ShowsEachKindAsABlock_WithVisibleLabels()
    {
        await using var session = await new FakeDeadlines().OpenAsync(server, width: 375, path: Path);
        var section = Section(session.Page);

        await Assertions.Expect(section.GetByRole(AriaRole.Combobox, new() { Name = "Zahlung: Übernahme" })).ToBeVisibleAsync();
        await Assertions.Expect(section.Locator("label[for=dl-kind-payment-lead]")).ToBeVisibleAsync();
        await Assertions.Expect(section.Locator("label[for=dl-kind-payment-lead]")).ToHaveTextAsync("Zahlung: Vorlauf (Tage)");
        await Assertions.Expect(section.GetByRole(AriaRole.Table, new() { Name = "Regeln für erkannte Fristarten" })).ToBeVisibleAsync();
        await Assertions.Expect(section.GetByRole(AriaRole.Rowheader)).ToHaveCountAsync(7);
        var width = await session.Page.EvaluateAsync<int>("() => document.documentElement.scrollWidth");
        Assert.True(width <= 375, $"Page scrolls sideways: {width} px");
    }

    [Fact]
    public async Task EnglishTexts_AreUsed()
    {
        await using var session = await new FakeDeadlines().OpenAsync(server, "en", path: Path);
        var section = session.Page.GetByRole(AriaRole.Region, new() { Name = "Deadline kinds" });

        await Assertions.Expect(section.GetByRole(AriaRole.Combobox, new() { Name = "Payment: Adoption" })).ToHaveValueAsync("Automatic");
        await Assertions.Expect(section.GetByRole(AriaRole.Spinbutton, new() { Name = "Payment: Lead time (days)" })).ToHaveValueAsync("3");
    }
}
