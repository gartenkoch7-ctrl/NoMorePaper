using Microsoft.Playwright;
using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.UI.Tests.Hosting;
using Xunit;

namespace NoMorePaper.UI.Tests.Contracts;

/// <summary>A second click while a call runs does nothing; a question closes when its action is no longer possible.</summary>
public sealed class ContractDoubleActionTests(ServerFixture server)
{
    [Fact]
    public async Task ADoubleClickOnCompare_AsksForTheAddressOnce_AndOpensOneDialog()
    {
        var contract = FakeContracts.Contract("Vattenfall");
        var fake = new FakeContracts(FakeContracts.Detail(contract, years: [new ContractYearDto(2025, 1000m, new MoneyDto(900m, "EUR"), false)]));
        var check = new FakeCheck24(FakeCheck24.Address("12345")) { AddressesDelayMs = 800 };
        await using var session = await fake.OpenAsync(server, path: $"/vertraege/{contract.Id}");
        await check.InstallAsync(session.Page);
        var page = session.Page;

        await page.Locator("main section").Last.GetByRole(AriaRole.Button, new() { Name = "Tarife vergleichen" }).ClickAsync(new() { ClickCount = 2 });

        await Assertions.Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(1);
        await page.WaitForTimeoutAsync(1000);
        Assert.Equal(1, check.AddressCalls);
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task TheEndQuestion_Closes_WhenTheContractWasEndedElsewhere()
    {
        var fake = FakeContracts.Sample();
        var id = fake.Items[1].Contract.Id;
        await using var session = await fake.OpenAsync(server, path: $"/vertraege/{id}");
        var page = session.Page;
        await page.GetByRole(AriaRole.Button, new() { Name = "Vertrag beenden", Exact = true }).ClickAsync();
        var question = page.GetByRole(AriaRole.Group, new() { Name = "Vertrag beenden?" });
        await Assertions.Expect(question).ToBeVisibleAsync();

        // Another member ends it first; the refusal reloads the contract, which can no longer be ended.
        fake.MarkEnded(id);
        fake.ActionStatus = 409;
        await question.GetByRole(AriaRole.Button, new() { Name = "Vertrag beenden" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Group, new() { Name = "Vertrag beenden?" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(".ct-title")).ToContainTextAsync("Beendet");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Vertrag beenden", Exact = true })).ToHaveCountAsync(0);
    }
}
