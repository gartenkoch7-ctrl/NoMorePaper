using Microsoft.Playwright;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.UI.Tests.Contracts;
using NoMorePaper.UI.Tests.Hosting;
using Xunit;

namespace NoMorePaper.UI.Tests.Cancellation;

/// <summary>An old preview answer never replaces a newer one; "Erneut versuchen" of the sender section keeps the focus.</summary>
public sealed class CancellationOrderAndRetryTests(ServerFixture server)
{
    [Fact]
    public async Task ASlowOldPreview_DoesNotReplaceTheNewerOne()
    {
        var contracts = FakeContracts.Sample();
        var fake = new FakeCancellation(contracts, FakeCancellation.Sender);
        fake.PreviewDelayMs[CancellationKindDto.Relocation] = 1500;
        await using var session = await fake.OpenAsync(server, $"/vertraege/{contracts.Items[1].Contract.Id}/kuendigung");
        var page = session.Page;
        var preview = page.Locator("#kd-preview");
        await Assertions.Expect(preview).ToContainTextAsync("Ordinary");

        // Relocation answers late; the radio for the ordinary kind is chosen again meanwhile.
        await page.GetByRole(AriaRole.Radio, new() { Name = "Kündigung wegen Umzug" }).CheckAsync();
        await page.GetByRole(AriaRole.Radio, new() { Name = "Ordentliche Kündigung" }).CheckAsync();
        await Assertions.Expect(preview).ToContainTextAsync("Ordinary");
        await page.WaitForTimeoutAsync(2000);

        await Assertions.Expect(preview).ToContainTextAsync("Ordinary");
        await Assertions.Expect(preview).Not.ToContainTextAsync("Relocation");
    }

    [Fact]
    public async Task RetryOfTheSenderSection_KeepsFocus_OnSuccessAndOnFailure()
    {
        var fake = new FakeCancellation(new FakeContracts(), FakeCancellation.Sender) { AddressesStatus = 500 };
        await using var session = await fake.OpenAsync(server, "/einstellungen");
        var page = session.Page;
        var retry = page.Locator("#kd-set-retry");
        await Assertions.Expect(retry).ToBeVisibleAsync();

        await retry.ClickAsync();
        await Assertions.Expect(retry).ToBeFocusedAsync();

        fake.AddressesStatus = 200;
        await retry.ClickAsync();
        await Assertions.Expect(page.Locator("#kd-settings-heading")).ToBeFocusedAsync();
        await Assertions.Expect(page.Locator("#kd-set-save")).ToBeVisibleAsync();
    }
}
