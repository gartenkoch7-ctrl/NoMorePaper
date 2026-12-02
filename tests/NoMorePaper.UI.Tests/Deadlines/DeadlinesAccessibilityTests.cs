using Microsoft.Playwright;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Deadlines;

/// <summary>axe-core finds no violations on the deadlines page and the deadline kinds, in both languages and each state.</summary>
public sealed class DeadlinesAccessibilityTests(ServerFixture server)
{
    public static TheoryData<string> Cultures() => new(SupportedCultures.All);

    private static string Text(string culture, string german, string english) => culture == SupportedCultures.German ? german : english;

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task List_WithTheDoneOnesShown_HasNoAxeViolations(string culture)
    {
        await using var session = await FakeDeadlines.Sample().OpenAsync(server, culture);
        var page = session.Page;
        await Assertions.Expect(page.GetByRole(AriaRole.Article)).ToHaveCountAsync(6);
        await AxeCheck.NoViolationsAsync(page);

        await page.Locator("#dl-done-toggle").ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Article)).ToHaveCountAsync(7);
        await AxeCheck.NoViolationsAsync(page);
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task EditOpen_HasNoAxeViolations(string culture)
    {
        await using var session = await FakeDeadlines.Sample().OpenAsync(server, culture);
        var page = session.Page;

        await page.GetByRole(AriaRole.Button, new() { Name = Text(culture, "Bearbeiten", "Edit"), Exact = true }).Nth(2).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Form)).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator("input[type=time]")).ToHaveCountAsync(1);
        await AxeCheck.NoViolationsAsync(page);

        await page.Locator("input[type=date]").FillAsync(string.Empty);
        await page.GetByRole(AriaRole.Button, new() { Name = Text(culture, "Speichern", "Save"), Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".dl-field-error")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(page);
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task DismissQuestion_HasNoAxeViolations(string culture)
    {
        await using var session = await FakeDeadlines.Sample().OpenAsync(server, culture);
        var page = session.Page;

        await page.GetByRole(AriaRole.Button, new() { Name = Text(culture, "Verwerfen", "Dismiss"), Exact = true }).First.ClickAsync();
        await Assertions.Expect(page.Locator(".nmp-confirm")).ToHaveCountAsync(1);

        await AxeCheck.NoViolationsAsync(page);
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task Empty_And_LoadError_HaveNoAxeViolations(string culture)
    {
        await using (var empty = await new FakeDeadlines().OpenAsync(server, culture))
        {
            await Assertions.Expect(empty.Page.Locator(".dl-empty")).ToBeVisibleAsync();
            await AxeCheck.NoViolationsAsync(empty.Page);
        }

        await using var failed = await new FakeDeadlines { ListStatus = 500 }.OpenAsync(server, culture);
        await Assertions.Expect(failed.Page.Locator(".nmp-notice-error")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(failed.Page);
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task NarrowList_WithAQuestionOpen_HasNoAxeViolations(string culture)
    {
        await using var session = await FakeDeadlines.Sample().OpenAsync(server, culture, width: 375);
        var page = session.Page;
        await Assertions.Expect(page.GetByRole(AriaRole.Article)).ToHaveCountAsync(6);
        await AxeCheck.NoViolationsAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = Text(culture, "Verwerfen", "Dismiss"), Exact = true }).First.ClickAsync();
        await Assertions.Expect(page.Locator(".nmp-confirm")).ToHaveCountAsync(1);
        await AxeCheck.NoViolationsAsync(page);
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task Kinds_WideAndNarrow_HaveNoAxeViolations(string culture)
    {
        await using (var wide = await new FakeDeadlines().OpenAsync(server, culture, path: "/fristen/einstellungen"))
        {
            await Assertions.Expect(wide.Page.GetByRole(AriaRole.Rowheader)).ToHaveCountAsync(7);
            await wide.Page.Locator("#dl-kind-other-lead").FillAsync("120");
            await wide.Page.Locator(".dl-kinds-actions button").ClickAsync();
            await Assertions.Expect(wide.Page.Locator(".dl-kinds .live-region.form-error")).Not.ToBeEmptyAsync();
            await AxeCheck.NoViolationsAsync(wide.Page);
        }

        await using var narrow = await new FakeDeadlines().OpenAsync(server, culture, width: 375, path: "/fristen/einstellungen");
        await Assertions.Expect(narrow.Page.Locator("label[for=dl-kind-other-lead]")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(narrow.Page);
    }

    [Fact]
    public async Task Overdue_IsSaidInWords_NotByColourAlone()
    {
        var overdue = FakeDeadlines.Entry("Steuerbescheid", new(2026, 12, 13), DeadlineKindDto.Objection);
        await using var session = await new FakeDeadlines(overdue).OpenAsync(server);

        await Assertions.Expect(session.Page.Locator(".dl-overdue")).ToHaveTextAsync("Überfällig seit 1 Tag");
    }
}
