using Microsoft.Playwright;
using NoMorePaper.Contracts.Calendar;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Calendar;

/// <summary>axe-core finds no violations in the calendar section, in both languages and each state, wide and narrow.</summary>
public sealed class CalendarAccessibilityTests(ServerFixture server)
{
    public static TheoryData<string> Cultures() => new(SupportedCultures.All);

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task NotConnected_WithAnError_HasNoAxeViolations(string culture)
    {
        await using var session = await new FakeCalendar { Refusal = ("appPassword", "auth") }.OpenAsync(server, culture);
        var page = session.Page;
        await Assertions.Expect(page.Locator("#cal-apple-id")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(page);

        await page.Locator("#cal-apple-id").FillAsync("anna@example.com");
        await page.Locator("#cal-password").FillAsync("abcd-efgh-ijkl-mnop");
        await page.Locator(".cal-form button[type=submit]").ClickAsync();
        await Assertions.Expect(page.Locator(".cal-section .live-region.form-error")).Not.ToBeEmptyAsync();
        await AxeCheck.NoViolationsAsync(page);
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task Connected_WithAProblem_AndTheQuestionOpen_HasNoAxeViolations(string culture)
    {
        await using var session = await new FakeCalendar { State = FakeCalendar.Connected(CalendarStatusDto.Throttled) }.OpenAsync(server, culture);
        var page = session.Page;
        await Assertions.Expect(page.Locator("#cal-disconnect")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(page);

        await page.Locator("#cal-disconnect").ClickAsync();
        await Assertions.Expect(page.Locator(".cal-section .nmp-confirm")).ToHaveCountAsync(1);
        await AxeCheck.NoViolationsAsync(page);
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task NarrowAndLoadError_HaveNoAxeViolations(string culture)
    {
        await using (var narrow = await new FakeCalendar().OpenAsync(server, culture, width: 375))
        {
            await Assertions.Expect(narrow.Page.Locator("#cal-password")).ToBeVisibleAsync();
            var width = await narrow.Page.EvaluateAsync<int>("() => document.documentElement.scrollWidth");
            Assert.True(width <= 375, $"Page scrolls sideways: {width} px");
            await AxeCheck.NoViolationsAsync(narrow.Page);
        }

        await using var failed = await new FakeCalendar { StatusCode = 500 }.OpenAsync(server, culture);
        await Assertions.Expect(failed.Page.Locator("#cal-retry")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(failed.Page);
    }
}
