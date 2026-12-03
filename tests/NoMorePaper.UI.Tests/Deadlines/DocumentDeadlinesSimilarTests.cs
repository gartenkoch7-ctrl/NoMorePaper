using Microsoft.Playwright;
using NoMorePaper.Contracts.Documents;
using NoMorePaper.UI.Tests.Classification;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.UI.Tests.Viewer;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Deadlines;

/// <summary>"Frist hinzufügen" next to a recognized deadline of the same kind and day (Stitch screen 20, M5 follow-up).</summary>
public sealed class DocumentDeadlinesSimilarTests(ServerFixture server)
{
    private async Task<(ViewerSession Viewer, FakeDeadlines Fake, Guid Id)> OpenAsync()
    {
        var id = Guid.NewGuid();
        var fake = new FakeDeadlines(
            FakeDeadlines.Entry("Brief", new(2026, 12, 15), correspondent: "Stadtwerke", automatic: true, documentId: id));
        var pdf = ViewerPdfs.TwoPages();
        var file = new DocumentFileDto("brief.pdf", "application/pdf", pdf.Length, "0");
        var detail = new DocumentDetailDto(id, ViewerPages.Title, DateTimeOffset.UtcNow, DocumentProcessingState.Done, null, file, file);
        var viewer = await ViewerPages.OpenAsync(
            server, SupportedCultures.German, pdf, prepare: fake.InstallAsync, detail: detail, fields: ClassificationSamples.Automatic(true));
        await viewer.Page.Locator(".dl-doc [data-dl-ready]").First.WaitForAsync();
        return (viewer, fake, id);
    }

    private static ILocator Section(IPage page) => page.Locator("section.dl-doc");

    private static async Task FillAsync(IPage page, string day, string? what)
    {
        await Section(page).GetByRole(AriaRole.Button, new() { Name = "Frist hinzufügen", Exact = true }).ClickAsync();
        var form = Section(page).GetByRole(AriaRole.Form);
        await form.GetByLabel("Datum").FillAsync(day);
        if (what is not null)
        {
            await form.GetByLabel("Beschreibung").FillAsync(what);
        }

        await form.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();
    }

    [Fact]
    public async Task OtherDescriptionOnTheSameDay_AsksFirst_AndSendsNothingYet()
    {
        var (viewer, fake, id) = await OpenAsync();
        await using var _ = viewer;
        var page = viewer.Page;

        await FillAsync(page, "2026-12-15", "Mahnung");

        var question = Section(page).GetByRole(AriaRole.Group, new() { Name = "Diese Frist gibt es schon?" });
        await Assertions.Expect(question).ToContainTextAsync("Für diesen Tag steht schon eine erkannte Frist: Zahlung: Stadtwerke");
        await Assertions.Expect(question.GetByRole(AriaRole.Heading, new() { Name = "Diese Frist gibt es schon?" })).ToBeFocusedAsync();
        await Assertions.Expect(Section(page).GetByRole(AriaRole.Form).GetByLabel("Datum")).ToBeDisabledAsync();
        Assert.DoesNotContain($"POST /api/documents/{id}/deadlines", fake.Calls);
    }

    [Fact]
    public async Task AddAnyway_SendsIt_AndSaysItWasAdded()
    {
        var (viewer, fake, id) = await OpenAsync();
        await using var _ = viewer;
        var page = viewer.Page;
        await FillAsync(page, "2026-12-15", "Mahnung");

        await Section(page).GetByRole(AriaRole.Button, new() { Name = "Trotzdem hinzufügen" }).ClickAsync();

        await Assertions.Expect(Section(page).GetByRole(AriaRole.Status)).ToContainTextAsync("Frist hinzugefügt.");
        await Assertions.Expect(Section(page).GetByRole(AriaRole.Article)).ToHaveCountAsync(2);
        Assert.Contains($"POST /api/documents/{id}/deadlines", fake.Calls);
    }

    [Fact]
    public async Task BackToTheForm_KeepsWhatWasEntered_AndSendsNothing()
    {
        var (viewer, fake, id) = await OpenAsync();
        await using var _ = viewer;
        var page = viewer.Page;
        await FillAsync(page, "2026-12-15", "Mahnung");

        await Section(page).GetByRole(AriaRole.Button, new() { Name = "Zurück zum Formular" }).ClickAsync();

        var form = Section(page).GetByRole(AriaRole.Form);
        await Assertions.Expect(form.GetByLabel("Datum")).ToBeFocusedAsync();
        await Assertions.Expect(form.GetByLabel("Beschreibung")).ToHaveValueAsync("Mahnung");
        await Assertions.Expect(Section(page).GetByRole(AriaRole.Group, new() { Name = "Diese Frist gibt es schon?" })).ToHaveCountAsync(0);
        Assert.DoesNotContain($"POST /api/documents/{id}/deadlines", fake.Calls);
    }

    [Fact]
    public async Task ExactlyTheRecognizedOne_IsNotAsked_AndSaysItWasConfirmed()
    {
        var (viewer, fake, id) = await OpenAsync();
        await using var _ = viewer;
        var page = viewer.Page;

        await FillAsync(page, "2026-12-15", null);

        await Assertions.Expect(Section(page).GetByRole(AriaRole.Status)).ToContainTextAsync("Die erkannte Frist wurde bestätigt.");
        Assert.Contains($"POST /api/documents/{id}/deadlines", fake.Calls);
    }
}
