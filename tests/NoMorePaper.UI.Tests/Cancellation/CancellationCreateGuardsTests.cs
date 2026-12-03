using Microsoft.Playwright;
using NoMorePaper.UI.Tests.Contracts;
using NoMorePaper.UI.Tests.Hosting;
using Xunit;

namespace NoMorePaper.UI.Tests.Cancellation;

/// <summary>"PDF erzeugen" while the letter keeps changing or is clicked twice, and the price hint's date.</summary>
public sealed class CancellationCreateGuardsTests(ServerFixture server)
{
    private static async Task<(FakeCancellation Fake, BrowserSession Session)> OpenAsync(ServerFixture server, FakeCancellation? prepared = null)
    {
        var contracts = FakeContracts.Sample();
        var fake = prepared ?? new FakeCancellation(contracts, FakeCancellation.Sender);
        var id = fake.Contracts.Items[1].Contract.Id;
        return (fake, await fake.OpenAsync(server, $"/vertraege/{id}/kuendigung"));
    }

    [Fact]
    public async Task TheDateOfTheNewestNotice_ComesFromThePreview_NotOnlyFromTheContractsAlert()
    {
        var fake = new FakeCancellation(FakeContracts.Sample(), FakeCancellation.Sender) { PriceNoticeFrom = new DateOnly(2026, 2, 3) };
        var (_, session) = await OpenAsync(server, fake);
        await using var _ = session;

        await Assertions.Expect(session.Page.Locator("#kd-kind-price-hint")).ToContainTextAsync("wegen der Preiserhöhung ab 03.02.2026");
    }

    [Fact]
    public async Task WithoutANotice_ThePriceHintSaysTheDateIsUnknown()
    {
        var (_, session) = await OpenAsync(server);
        await using var _ = session;

        await Assertions.Expect(session.Page.Locator("#kd-kind-price-hint")).ToContainTextAsync("wegen einer Preiserhöhung");
    }

    [Fact]
    public async Task AnEndlessStreamOfChanges_StopsAfterFiveTries_SaysSo_AndMakesNoPdf()
    {
        var (fake, session) = await OpenAsync(server);
        await using var owner = session;
        var page = session.Page;
        await Assertions.Expect(page.Locator("#kd-preview")).ToContainTextAsync("Anna Beispiel");
        var from = fake.PreviewCount;

        // Each try of the page makes one change on the page, which asks for one more preview: the try is always stale.
        // The request that such a change causes is told apart by the flag and causes no further change. The answer of a
        // preview is held until its change has gone out, so the change never races the answer.
        var changePending = 0;
        var changesSent = new System.Collections.Concurrent.ConcurrentDictionary<int, TaskCompletionSource>();
        fake.PreviewGate = number => changesSent.TryGetValue(number, out var sent) ? sent.Task : Task.CompletedTask;
        fake.OnPreview = (number, current) =>
        {
            if (Interlocked.Exchange(ref changePending, 1) == 1 || number - from > 20)
            {
                Interlocked.Exchange(ref changePending, 0);
                return;
            }

            var sent = changesSent.GetOrAdd(number, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
            _ = Task.Run(async () =>
            {
                try
                {
                    await current.Locator("#kd-name").FillAsync($"Anna {number}");
                    // Tab, as in the other tests: it is what makes the browser send the change event.
                    await current.Locator("#kd-name").PressAsync("Tab");
                }
                catch (PlaywrightException)
                {
                    // The page is gone at the end of the test.
                }
                finally
                {
                    sent.TrySetResult();
                }
            });
        };
        await page.GetByRole(AriaRole.Button, new() { Name = "PDF erzeugen" }).ClickAsync();

        await Assertions.Expect(page.Locator("#main-content .live-region[role=alert]")).ToContainTextAsync("Die Angaben haben sich geändert.", new() { Timeout = 30000 });
        fake.OnPreview = null;
        fake.PreviewGate = null;
        Assert.Equal(0, fake.CreateCount);
        await Assertions.Expect(page.Locator("#kd-done-heading")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task ADoubleClickOnCreate_MakesOneLetter()
    {
        var (fake, session) = await OpenAsync(server);
        await using var _ = session;
        var page = session.Page;
        await Assertions.Expect(page.Locator("#kd-preview")).ToContainTextAsync("Anna Beispiel");
        fake.AllPreviewsDelayMs = 600;

        await page.GetByRole(AriaRole.Button, new() { Name = "PDF erzeugen" }).ClickAsync(new() { ClickCount = 2 });

        await Assertions.Expect(page.Locator("#kd-done-heading")).ToBeVisibleAsync();
        await page.WaitForTimeoutAsync(1500);
        Assert.Equal(1, fake.CreateCount);
    }
}
