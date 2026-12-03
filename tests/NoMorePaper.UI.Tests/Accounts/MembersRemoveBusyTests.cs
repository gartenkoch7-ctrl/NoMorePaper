using Microsoft.Playwright;
using NoMorePaper.Contracts.Accounts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Accounts;

/// <summary>Removing a member can take up to 20 s (the iCloud calendar is disconnected first): the box says so (Stitch 10, M5 follow-up).</summary>
public sealed class MembersRemoveBusyTests(ServerFixture server)
{
    private static readonly AccountDto _admin = new(Guid.NewGuid(), "anna", "Anna Beispiel", true);
    private static readonly AccountDto _ben = new(Guid.NewGuid(), "ben", "Ben Beispiel", false);

    [Fact]
    public async Task Remove_WhileTheCallRuns_SaysSo_IgnoresASecondClick_AndEndsAnnounced()
    {
        var mocks = new AccountMocks();
        var fake = new FakeAccounts { IsAdmin = true };
        var gate = new TaskCompletionSource();
        var deletes = 0;
        await using var session = await server.OpenAsync("/mitglieder", SupportedCultures.German, signedIn: true, async page =>
        {
            await fake.InstallAsync(page, signedIn: true);
            await mocks.RespondAsync(page, "GET", "/api/members", 200, new[] { _admin, _ben });
            await page.RouteAsync($"**/api/members/{_ben.Id}", async route =>
            {
                if (route.Request.Method != "DELETE")
                {
                    await route.FallbackAsync();
                    return;
                }

                deletes++;
                await gate.Task;
                await route.FulfillAsync(new RouteFulfillOptions { Status = 204 });
            });
        });
        var page = session.Page;

        await page.GetByRole(AriaRole.Button, new() { Name = "Entfernen: Ben Beispiel" }).ClickAsync();
        var confirm = page.GetByRole(AriaRole.Button, new() { Name = "Ja, entfernen" });
        await confirm.ClickAsync();

        await Assertions.Expect(page.Locator(".nmp-confirm-busy")).ToContainTextAsync("Wird entfernt … das kann bis zu 20 Sekunden dauern");
        await Assertions.Expect(confirm).ToHaveAttributeAsync("aria-disabled", "true");
        await confirm.ClickAsync(new LocatorClickOptions { Force = true });
        await page.Keyboard.PressAsync("Escape");
        await page.WaitForTimeoutAsync(300); // Blazor handles the keydown asynchronously
        await Assertions.Expect(page.GetByRole(AriaRole.Group, new() { Name = "Ben Beispiel wirklich entfernen?" })).ToBeVisibleAsync();

        gate.SetResult();

        await Assertions.Expect(page.Locator("main [role=status]").First).ToContainTextAsync("Ben Beispiel wurde entfernt.");
        Assert.Equal(1, deletes);
    }
}
