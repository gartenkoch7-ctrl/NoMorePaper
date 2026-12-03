using Microsoft.Playwright;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Deadlines;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Start;

/// <summary>The card "Nächste Fristen" on the start page (Stitch screen 19).</summary>
public sealed class StartDeadlinesTests(ServerFixture server)
{
    private static DeadlineDto[] Five() =>
    [
        FakeDeadlines.Entry("Rechnung Dezember", new(2026, 12, 15), correspondent: "Stadtwerke", euro: 84.20m),
        FakeDeadlines.Entry("Terminzettel", new(2026, 12, 16), DeadlineKindDto.Appointment, "Zahnarzt", time: new(10, 30)),
        FakeDeadlines.Entry("Schreiben Hausverwaltung", new(2026, 12, 17), DeadlineKindDto.Submission, "Hausverwaltung", "Nebenkostenbelege"),
        FakeDeadlines.Entry("Personalausweis-Kopie", new(2027, 1, 1), DeadlineKindDto.Expiry, "Personalausweis"),
        FakeDeadlines.Entry("Versicherungspolice", new(2026, 12, 28), DeadlineKindDto.Cancellation, "Haftpflicht"),
    ];

    private static ILocator Card(IPage page) => page.Locator("section[aria-labelledby=start-deadlines-heading]");

    private static string Text(string culture, string german, string english) => culture == SupportedCultures.German ? german : english;

    [Fact]
    public async Task Card_ShowsTheRows_TheOverdueCount_AndTheLinks()
    {
        var rows = Five();
        await using var session = await new FakeStart { ReviewCount = 0, Upcoming = new(1, rows) }.OpenAsync(server);
        var card = Card(session.Page);

        await Assertions.Expect(card.Locator("h2")).ToHaveTextAsync("Nächste Fristen");
        await Assertions.Expect(card.Locator("li")).ToHaveCountAsync(5);
        await Assertions.Expect(card.Locator(".dl-overdue")).ToHaveTextAsync("1 überfällig");
        await Assertions.Expect(card.Locator("li").First).ToContainTextAsync("Zahlung: Stadtwerke, 84,20 €");
        await Assertions.Expect(card.Locator("li").Nth(1)).ToContainTextAsync("Termin: Zahnarzt, 10:30");
        await Assertions.Expect(card.GetByRole(AriaRole.Link, new() { Name = "Rechnung Dezember öffnen" }))
            .ToHaveAttributeAsync("href", $"dokumente/{rows[0].DocumentId}");
        await Assertions.Expect(card.GetByRole(AriaRole.Link, new() { Name = "Alle Fristen" })).ToHaveAttributeAsync("href", "fristen");
    }

    [Fact]
    public async Task Card_Date_IsReadInLongForm_TheShortOneIsHiddenFromScreenReaders()
    {
        await using var session = await new FakeStart { ReviewCount = 0, Upcoming = new(0, Five()) }.OpenAsync(server);
        var date = Card(session.Page).Locator("time").First;

        await Assertions.Expect(date).ToHaveAttributeAsync("datetime", "2026-12-15");
        await Assertions.Expect(date.Locator("[aria-hidden=true]")).ToContainTextAsync("15.12.2026");
        await Assertions.Expect(date.Locator(".nmp-visually-hidden")).ToContainTextAsync("Dienstag, 15. Dezember 2026");
    }

    [Fact]
    public async Task Card_WithoutOverdue_HasNoBadge_AndWithoutDeadlines_SaysSo()
    {
        await using var session = await new FakeStart { ReviewCount = 0 }.OpenAsync(server);
        var card = Card(session.Page);

        await Assertions.Expect(card).ToContainTextAsync("Keine Fristen in den nächsten 14 Tagen.");
        await Assertions.Expect(card.Locator(".dl-overdue")).ToHaveCountAsync(0);
        await Assertions.Expect(card.GetByRole(AriaRole.Link, new() { Name = "Alle Fristen" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Card_WhenTheCallFails_ShowsAnError_AndRetryLoadsAgain()
    {
        var fake = new FakeStart { ReviewCount = 0, UpcomingStatus = 500 };
        await using var session = await fake.OpenAsync(server);
        var card = Card(session.Page);

        await Assertions.Expect(card.Locator(".nmp-notice-error")).ToContainTextAsync("Fristen konnten nicht geladen werden.");
        fake.UpcomingStatus = 200;
        fake.Upcoming = new(0, Five());
        await card.GetByRole(AriaRole.Button, new() { Name = "Erneut versuchen" }).ClickAsync();

        await Assertions.Expect(card.Locator("li")).ToHaveCountAsync(5);
        await Assertions.Expect(card.GetByRole(AriaRole.Heading, new() { Name = "Nächste Fristen" })).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Card_StandsDirectlyBelowTheReviewCard()
    {
        await using var session = await new FakeStart { ReviewCount = 0 }.OpenAsync(server);
        var order = await session.Page.Locator(".start-cards > section").EvaluateAllAsync<string[]>("e => e.map(x => x.getAttribute('aria-labelledby'))");

        Assert.Equal(["start-review-heading", "start-deadlines-heading"], order.Take(2));
    }

    [Theory]
    [InlineData(SupportedCultures.German)]
    [InlineData(SupportedCultures.English)]
    public async Task Card_HasNoAxeViolations(string culture)
    {
        await using var session = await new FakeStart { ReviewCount = 2, Upcoming = new(1, Five()) }.OpenAsync(server, culture);
        await Assertions.Expect(Card(session.Page).Locator("li")).ToHaveCountAsync(5);
        await Assertions.Expect(session.Page.Locator("section[aria-labelledby=start-review-heading] h2")).ToBeVisibleAsync();

        await AxeCheck.NoViolationsAsync(session.Page);
        Assert.Contains(Text(culture, "überfällig", "overdue"), await Card(session.Page).InnerTextAsync());
    }
}
