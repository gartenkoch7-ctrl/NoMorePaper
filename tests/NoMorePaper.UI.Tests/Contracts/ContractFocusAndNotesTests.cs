using Microsoft.Playwright;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.UI.Tests.Supply.Alerts;
using Xunit;

namespace NoMorePaper.UI.Tests.Contracts;

/// <summary>Where focus lands after a refused action, and that a price rise is said once on the contract page (M6 review).</summary>
public sealed class ContractFocusAndNotesTests(ServerFixture server)
{
    [Fact]
    public async Task ARefusedConfirm_ForACardThatIsGone_PutsFocusOnTheContractsHeading()
    {
        var fake = FakeContracts.Sample();
        fake.ActionStatus = 409;
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        await Assertions.Expect(page.GetByRole(AriaRole.Article)).ToHaveCountAsync(1);

        // Another member decided the suggestion meanwhile.
        fake.Remove(fake.Items[0].Contract.Id);
        await page.GetByRole(AriaRole.Button, new() { Name = "Bestätigen" }).ClickAsync();

        await Assertions.Expect(page.Locator("main .live-region.form-error")).ToContainTextAsync("neu geladen");
        await Assertions.Expect(page.Locator("#ct-mine-heading")).ToBeFocusedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Article)).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task ARefusedEnd_KeepsTheQuestionOpen_AndFocusOnTheDate()
    {
        var fake = FakeContracts.Sample();
        fake.ActionStatus = 409;
        var id = fake.Items[1].Contract.Id;
        await using var session = await fake.OpenAsync(server, path: $"/vertraege/{id}");
        var page = session.Page;
        await page.GetByRole(AriaRole.Button, new() { Name = "Vertrag beenden", Exact = true }).ClickAsync();
        var question = page.GetByRole(AriaRole.Group, new() { Name = "Vertrag beenden?" });

        await question.GetByRole(AriaRole.Button, new() { Name = "Vertrag beenden" }).ClickAsync();

        await Assertions.Expect(page.Locator("main .live-region.form-error")).ToContainTextAsync("neu geladen");
        await Assertions.Expect(question).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByLabel("Letzter Tag")).ToBeFocusedAsync();
    }

    [Fact]
    public async Task APriceRise_IsSaidOnce_WithTheComparisonOfferedRightThere()
    {
        var fake = new FakeAlerts(FakeContracts.Sample());
        fake.Alerts.Add(FakeAlerts.PriceIncrease);
        var id = fake.Contracts.Items[1].Contract.Id;
        fake.Contracts.SetPriceAlert(id, new PriceAlertDto(Guid.NewGuid(), id, new DateOnly(2027, 4, 1), 0.30m, 0.33m, null, null, null, "EUR", null, null));
        await using var session = await fake.OpenAsync(server, $"/vertraege/{id}");
        var page = session.Page;

        await Assertions.Expect(page.GetByText("Preiserhöhung angekündigt, gültig ab 01.04.2027.")).ToBeVisibleAsync();

        // The notes section would repeat it; the notice above already says it.
        await Assertions.Expect(page.Locator("section.al-section")).ToContainTextAsync("Keine Hinweise.");
        await Assertions.Expect(page.Locator("section.al-section").GetByRole(AriaRole.Listitem)).ToHaveCountAsync(0);
        var price = page.Locator("main section").Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = "Preis aktuell", Exact = true }) });
        await Assertions.Expect(price.GetByRole(AriaRole.Button, new() { Name = "Tarife vergleichen" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task RetryOfTheNotes_KeepsFocus_OnSuccessAndOnFailure()
    {
        var fake = new FakeAlerts(FakeContracts.Sample()) { ReadStatus = 500 };
        await using var session = await fake.OpenAsync(server, $"/vertraege/{fake.Contracts.Items[1].Contract.Id}");
        var page = session.Page;
        var retry = page.Locator("#al-retry");
        await Assertions.Expect(retry).ToBeVisibleAsync();

        await retry.ClickAsync();
        await Assertions.Expect(retry).ToBeFocusedAsync();

        fake.ReadStatus = 200;
        await retry.ClickAsync();
        await Assertions.Expect(page.Locator("#al-heading")).ToBeFocusedAsync();
    }

    [Fact]
    public async Task RetryOfTheNotesSettings_KeepsFocus_OnSuccessAndOnFailure()
    {
        var fake = new FakeAlerts(FakeContracts.Sample()) { ReadStatus = 500 };
        await using var session = await fake.OpenAsync(server, "/einstellungen");
        var page = session.Page;
        var retry = page.Locator("#al-set-retry");
        await Assertions.Expect(retry).ToBeVisibleAsync();

        await retry.ClickAsync();
        await Assertions.Expect(retry).ToBeFocusedAsync();

        fake.ReadStatus = 200;
        await retry.ClickAsync();
        await Assertions.Expect(page.Locator("#al-set-heading")).ToBeFocusedAsync();
    }
}
