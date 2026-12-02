using Microsoft.Playwright;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Contracts.Documents;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Classification;
using NoMorePaper.UI.Tests.Viewer;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Deadlines;

/// <summary>The section "Fristen" in the tab "Angaben" of the viewer (Stitch screen 20).</summary>
public sealed class DocumentDeadlinesTests(ServerFixture server)
{
    private static string Text(string culture, string german, string english) => culture == SupportedCultures.German ? german : english;

    private static async Task<ViewerSession> OpenAsync(
        ServerFixture server, FakeDeadlines fake, Guid id, string culture = SupportedCultures.German, bool canEdit = true)
    {
        var pdf = ViewerPdfs.TwoPages();
        var file = new DocumentFileDto("brief.pdf", "application/pdf", pdf.Length, "0");
        var detail = new DocumentDetailDto(id, ViewerPages.Title, DateTimeOffset.UtcNow, DocumentProcessingState.Done, null, file, file);
        var viewer = await ViewerPages.OpenAsync(
            server, culture, pdf, prepare: fake.InstallAsync, detail: detail, fields: ClassificationSamples.Automatic(canEdit));
        await viewer.Page.Locator(".dl-doc [data-dl-ready]").First.WaitForAsync();
        return viewer;
    }

    private static (FakeDeadlines Fake, Guid Id) Sample()
    {
        var id = Guid.NewGuid();
        return (new FakeDeadlines(
            FakeDeadlines.Entry("Brief", new(2026, 12, 15), correspondent: "Stadtwerke", euro: 84.20m, automatic: true, inCalendar: true, documentId: id),
            FakeDeadlines.Entry("Brief", new(2027, 1, 11), DeadlineKindDto.Cancellation, what: "Stromvertrag", state: DeadlineStateDto.Done, documentId: id),
            FakeDeadlines.Entry("Anderes", new(2026, 12, 20), documentId: Guid.NewGuid())), id);
    }

    private static ILocator Section(IPage page) => page.Locator("section.dl-doc");

    private static ILocator Button(IPage page, string name) =>
        Section(page).GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    [Fact]
    public async Task Section_ListsOnlyThisDocumentsDeadlines_Compact_UnderItsHeading()
    {
        var (fake, id) = Sample();
        await using var viewer = await OpenAsync(server, fake, id);
        var section = Section(viewer.Page);

        await Assertions.Expect(section.GetByRole(AriaRole.Heading, new() { Name = "Fristen", Level = 2 })).ToBeVisibleAsync();
        await Assertions.Expect(section.GetByRole(AriaRole.Article)).ToHaveCountAsync(2);
        await Assertions.Expect(section.GetByRole(AriaRole.Article).First).ToContainTextAsync("Zahlung: Stadtwerke, 84,20 €");
        await Assertions.Expect(section.GetByRole(AriaRole.Article).First).ToContainTextAsync("Automatisch erkannt");
        await Assertions.Expect(section.GetByRole(AriaRole.Article).Last).ToContainTextAsync("Erledigt");
        await Assertions.Expect(section.GetByRole(AriaRole.Link)).ToHaveCountAsync(0);
        await Assertions.Expect(section.Locator(".dl-kind")).ToHaveCountAsync(0);
        await Assertions.Expect(viewer.Page.Locator("#doc-fields-panel section.dl-doc")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Section_WithoutDeadlines_SaysSo()
    {
        var id = Guid.NewGuid();
        await using var viewer = await OpenAsync(server, new FakeDeadlines(), id);

        await Assertions.Expect(Section(viewer.Page)).ToContainTextAsync("Für dieses Dokument gibt es keine Fristen.");
    }

    [Fact]
    public async Task Confirm_CallsTheApi_SaysIt_AndKeepsFocusOnTheEntry()
    {
        var (fake, id) = Sample();
        await using var viewer = await OpenAsync(server, fake, id);
        var page = viewer.Page;

        await Button(page, "Bestätigen").ClickAsync();

        await Assertions.Expect(Section(page).GetByRole(AriaRole.Status)).ToContainTextAsync("Frist bestätigt.");
        await Assertions.Expect(Button(page, "Bestätigen")).ToHaveCountAsync(0);
        Assert.Contains(fake.Calls, call => call.EndsWith("/confirm", StringComparison.Ordinal));
        await Assertions.Expect(Section(page).GetByRole(AriaRole.Article).First.GetByRole(AriaRole.Heading)).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Dismiss_AsksFirst_ThenRemovesTheEntry()
    {
        var (fake, id) = Sample();
        await using var viewer = await OpenAsync(server, fake, id);
        var page = viewer.Page;

        await Button(page, "Verwerfen").ClickAsync();
        await Assertions.Expect(Section(page).Locator(".nmp-confirm")).ToBeVisibleAsync();
        await Section(page).Locator(".nmp-confirm").GetByRole(AriaRole.Button, new() { Name = "Verwerfen" }).ClickAsync();

        await Assertions.Expect(Section(page).GetByRole(AriaRole.Article)).ToHaveCountAsync(1);
        await Assertions.Expect(Section(page).GetByRole(AriaRole.Status)).ToContainTextAsync("Frist verworfen.");
    }

    [Fact]
    public async Task Add_OpensTheFormInThePage_FocusesIt_AndShowsTheNewDeadline()
    {
        var (fake, id) = Sample();
        await using var viewer = await OpenAsync(server, fake, id);
        var page = viewer.Page;

        await Button(page, "Frist hinzufügen").ClickAsync();
        var form = Section(page).GetByRole(AriaRole.Form);
        await Assertions.Expect(form.GetByRole(AriaRole.Heading, new() { Name = "Frist hinzufügen" })).ToBeVisibleAsync();
        await Assertions.Expect(form.GetByLabel("Art")).ToBeFocusedAsync();
        await Assertions.Expect(form.Locator("input[type=time]")).ToHaveCountAsync(0);
        await form.GetByLabel("Art").SelectOptionAsync("Appointment");
        await Assertions.Expect(form.Locator("input[type=time]")).ToHaveCountAsync(1);
        await form.GetByLabel("Datum").FillAsync("2026-12-18");
        await form.GetByLabel("Uhrzeit").FillAsync("09:15");
        await form.GetByLabel("Beschreibung").FillAsync("Zählerablesung");
        await form.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();

        await Assertions.Expect(Section(page).GetByRole(AriaRole.Article)).ToHaveCountAsync(3);
        await Assertions.Expect(Section(page).GetByRole(AriaRole.Status)).ToContainTextAsync("Frist hinzugefügt.");
        await Assertions.Expect(Section(page).GetByRole(AriaRole.Form)).ToHaveCountAsync(0);
        await Assertions.Expect(Section(page)).ToContainTextAsync("Termin: Zählerablesung, 09:15");
        Assert.Contains($"POST /api/documents/{id}/deadlines", fake.Calls);
    }

    [Fact]
    public async Task Add_WithoutDate_SaysSoAtTheField_AndSendsNothing()
    {
        var (fake, id) = Sample();
        await using var viewer = await OpenAsync(server, fake, id);
        var page = viewer.Page;

        await Button(page, "Frist hinzufügen").ClickAsync();
        await Section(page).GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();

        await Assertions.Expect(Section(page).Locator(".dl-field-error")).ToContainTextAsync("Bitte ein Datum angeben.");
        await Assertions.Expect(Section(page).GetByLabel("Datum")).ToBeFocusedAsync();
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public async Task Add_Cancel_ClosesTheForm_AndFocusReturnsToTheButton()
    {
        var (fake, id) = Sample();
        await using var viewer = await OpenAsync(server, fake, id);
        var page = viewer.Page;

        await Button(page, "Frist hinzufügen").ClickAsync();
        await Section(page).GetByRole(AriaRole.Button, new() { Name = "Abbrechen" }).ClickAsync();

        await Assertions.Expect(Section(page).GetByRole(AriaRole.Form)).ToHaveCountAsync(0);
        await Assertions.Expect(Button(page, "Frist hinzufügen")).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Add_Refused_ShowsTheError_AndTheFormStaysWithoutAnAddedEntry()
    {
        var (fake, id) = Sample();
        fake.ActionStatus = 500;
        await using var viewer = await OpenAsync(server, fake, id);
        var page = viewer.Page;

        await Button(page, "Frist hinzufügen").ClickAsync();
        await Section(page).GetByLabel("Datum").FillAsync("2026-12-18");
        await Section(page).GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();

        await Assertions.Expect(Section(page).Locator(".nmp-notice-error")).ToBeVisibleAsync();
        await Assertions.Expect(Section(page).GetByRole(AriaRole.Form)).ToBeVisibleAsync();
        await Assertions.Expect(Section(page).GetByRole(AriaRole.Article)).ToHaveCountAsync(2);
    }

    [Fact]
    public async Task ReadOnlyAccount_HasNoAddButton()
    {
        var (fake, id) = Sample();
        await using var viewer = await OpenAsync(server, fake, id, canEdit: false);

        await Assertions.Expect(Section(viewer.Page).GetByRole(AriaRole.Article)).ToHaveCountAsync(2);
        await Assertions.Expect(Button(viewer.Page, "Frist hinzufügen")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task LoadError_ShowsAnError_AndRetryLoadsAgain()
    {
        var (fake, id) = Sample();
        fake.ListStatus = 500;
        await using var viewer = await OpenAsync(server, fake, id);
        var page = viewer.Page;

        await Assertions.Expect(Section(page).Locator(".nmp-notice-error")).ToBeVisibleAsync();
        fake.ListStatus = 200;
        await Button(page, "Erneut versuchen").ClickAsync();

        await Assertions.Expect(Section(page).GetByRole(AriaRole.Article)).ToHaveCountAsync(2);
    }

    [Theory]
    [InlineData(SupportedCultures.German)]
    [InlineData(SupportedCultures.English)]
    public async Task Section_AndForm_HaveNoAxeViolations(string culture)
    {
        var (fake, id) = Sample();
        await using var viewer = await OpenAsync(server, fake, id, culture);
        var page = viewer.Page;
        await ViewerPages.WaitUntilShownAsync(page);
        await AxeCheck.NoViolationsAsync(page);

        await Button(page, Text(culture, "Frist hinzufügen", "Add deadline")).ClickAsync();
        await Assertions.Expect(Section(page).GetByRole(AriaRole.Form)).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(page);

        await Section(page).GetByRole(AriaRole.Button, new() { Name = Text(culture, "Speichern", "Save"), Exact = true }).ClickAsync();
        await Assertions.Expect(Section(page).Locator(".dl-field-error")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(page);
    }
}
