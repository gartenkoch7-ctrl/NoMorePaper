using Microsoft.Playwright;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Readings;

/// <summary>The measurement page of a contract (Stitch 22e, M6 track E): hand form, errors at the field, refresh after saving.</summary>
public sealed class MeasurementPageTests(ServerFixture server)
{
    public static TheoryData<string> Cultures() => new(SupportedCultures.All);

    [Fact]
    public async Task ThePath_NamesTheContract_AndLinksBackToIt()
    {
        var fake = new FakeReadings();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Messung erfassen");

        var link = page.GetByRole(AriaRole.Navigation).GetByRole(AriaRole.Link, new() { Name = "Vattenfall – Strom" });
        await Assertions.Expect(link).ToHaveAttributeAsync("href", $"vertraege/{fake.ContractId}");
    }

    [Fact]
    public async Task ASavedValue_IsSaid_ShownInTheTable_AndFocusReturnsToTheField()
    {
        var fake = new FakeReadings();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var field = page.GetByLabel("Zählerstand", new() { Exact = false }).First;

        await field.FillAsync("12.400");
        await page.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).First.ClickAsync();

        await Assertions.Expect(page.Locator(".read-note").First).ToContainTextAsync("12.400");
        await Assertions.Expect(page.Locator("table.read-table")).ToContainTextAsync("12.400");
        await Assertions.Expect(page.Locator("#read-value")).ToBeFocusedAsync();
    }

    [Fact]
    public async Task AWrongValue_IsNamedAtTheField_AndFocusGoesThere()
    {
        var fake = new FakeReadings();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await page.Locator("#read-value").FillAsync("abc");
        await page.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).First.ClickAsync();

        var field = page.Locator("#read-value");
        await Assertions.Expect(field).ToBeFocusedAsync();
        await Assertions.Expect(field).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(field).ToHaveAttributeAsync("aria-describedby", "read-value-hint read-value-error");
        await Assertions.Expect(page.Locator("#read-value-error")).ToContainTextAsync("Zählerstand");
        Assert.Empty(fake.Bodies);

        // Typing clears the error text and its link to the field.
        await field.FillAsync("12.400");
        await Assertions.Expect(page.Locator("#read-value-error")).ToHaveCountAsync(0);
        await Assertions.Expect(field).Not.ToHaveAttributeAsync("aria-invalid", "true");
    }

    [Fact]
    public async Task AValueRefusedByTheServer_KeepsItsReasonAtTheField()
    {
        var fake = new FakeReadings { SaveStatus = 400 };
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await page.Locator("#read-value").FillAsync("12.400");
        await page.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).First.ClickAsync();

        await Assertions.Expect(page.Locator("#read-value-error")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#read-value")).ToBeFocusedAsync();
        await Assertions.Expect(page.Locator("#read-value")).ToHaveAttributeAsync("aria-describedby", "read-value-hint read-value-error");
    }

    [Fact]
    public async Task AFailedRefreshAfterSaving_KeepsTheForm_SaysSo_AndRetryWorks()
    {
        var fake = new FakeReadings { FailReadAfterSave = true };
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        await page.Locator("#read-value").FillAsync("12.400");

        await page.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).First.ClickAsync();

        // The value is stored; the page keeps its layout and the focus, and the error is a notice above it.
        var retry = page.Locator("#read-retry");
        await Assertions.Expect(retry).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#read-value")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#read-value")).ToBeFocusedAsync();
        await Assertions.Expect(page.Locator(".read-note").First).ToContainTextAsync("12.400");

        fake.ReadStatus = 200;
        await retry.ClickAsync();

        await Assertions.Expect(page.Locator("table.read-table")).ToContainTextAsync("12.400");
        await Assertions.Expect(retry).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator("#read-value")).ToBeFocusedAsync();
    }

    [Fact]
    public async Task RetryAfterAFailedFirstLoad_PutsFocusOnTheValueField()
    {
        var fake = new FakeReadings { ReadStatus = 500 };
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var retry = page.Locator("#read-retry");
        await Assertions.Expect(retry).ToBeVisibleAsync();

        await retry.ClickAsync();
        await Assertions.Expect(retry).ToBeFocusedAsync();

        fake.ReadStatus = 200;
        await retry.ClickAsync();

        await Assertions.Expect(page.Locator("#read-value")).ToBeFocusedAsync();
    }

    [Fact]
    public async Task ASecondFailedLoad_IsInsertedAgain_SoItIsAnnouncedAgain()
    {
        var fake = new FakeReadings { ReadStatus = 500 };
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var alert = page.Locator("main [role=alert]").Filter(new() { HasText = "konnte nicht geladen" });
        await Assertions.Expect(alert).ToBeVisibleAsync();
        await alert.EvaluateAsync("element => element.setAttribute('data-first', 'true')");

        await page.Locator("#read-retry").ClickAsync();

        // The same words again, but a new element: screen readers announce an inserted alert, not an unchanged one.
        await Assertions.Expect(alert).ToBeVisibleAsync();
        await Assertions.Expect(alert).Not.ToHaveAttributeAsync("data-first", "true");
    }

    [Fact]
    public async Task AnUnusualValue_AsksFirst_AndStoresOnlyAfterConfirming()
    {
        var fake = new FakeReadings();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        await page.Locator("#read-value").FillAsync("999.999");
        await page.GetByRole(AriaRole.Button, new() { Name = "Speichern" }).First.ClickAsync();

        await Assertions.Expect(page.Locator("#read-odd-heading")).ToBeFocusedAsync();
        Assert.Single(fake.Bodies);

        await page.Locator(".nmp-confirm").GetByRole(AriaRole.Button, new() { Name = "Trotzdem speichern" }).ClickAsync();

        await Assertions.Expect(page.Locator("table.read-table")).ToContainTextAsync("999.999");
        Assert.Equal(2, fake.Bodies.Count);
        Assert.Contains("\"confirmedUnusual\":true", fake.Bodies[1], StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task ThePage_HasNoAxeViolations_AlsoWithAnErrorAndTheUnusualQuestion(string culture)
    {
        var fake = new FakeReadings();
        await using var session = await fake.OpenAsync(server, culture);
        var page = session.Page;
        await Assertions.Expect(page.Locator("table.read-table")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(page);

        await page.Locator("#read-value").FillAsync("abc");
        await page.Locator("form.read-form button[type=submit]").ClickAsync();
        await Assertions.Expect(page.Locator("#read-value-error")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(page);

        await page.Locator("#read-value").FillAsync("999999");
        await page.Locator("form.read-form button[type=submit]").ClickAsync();
        await Assertions.Expect(page.Locator("#read-odd-heading")).ToBeFocusedAsync();
        await AxeCheck.NoViolationsAsync(page);
    }
}
