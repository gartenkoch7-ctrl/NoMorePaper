using Microsoft.Playwright;
using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.UI.Tests.Hosting;
using Xunit;

namespace NoMorePaper.UI.Tests.Contracts;

/// <summary>The CHECK24 dialog of the contract page for gas, water, a part year, a missing postcode and the price notice.</summary>
public sealed class ContractCheck24VariantsTests(ServerFixture server)
{
    private static readonly ContractYearDto[] _fullYear = [new(2025, 1000m, new MoneyDto(900m, "EUR"), false)];

    private static async Task<(FakeCheck24 Check, BrowserSession Session)> OpenAsync(
        ServerFixture server, ContractDto contract, ContractYearDto[]? years = null, int addressesStatus = 200, PriceAlertDto? alert = null)
    {
        var fake = new FakeContracts(FakeContracts.Detail(contract, years: years ?? []));
        if (alert is not null)
        {
            fake.SetPriceAlert(contract.Id, alert with { ContractId = contract.Id });
        }

        var check = new FakeCheck24(FakeCheck24.Address("12345")) { AddressesStatus = addressesStatus };
        var session = await fake.OpenAsync(server, path: $"/vertraege/{contract.Id}");
        await check.InstallAsync(session.Page);
        return (check, session);
    }

    private static ContractDto Gas(decimal? factor)
    {
        var contract = FakeContracts.Contract("Erdgas Süd", CommodityDto.Gas, term: new ContractTermDto(new DateOnly(2024, 1, 1), 12, 12));
        return contract with { Meter = contract.Meter! with { KilowattHoursPerCubicMetre = factor } };
    }

    private static async Task OpenDialogAsync(IPage page)
    {
        await page.Locator("main section").Last.GetByRole(AriaRole.Button, new() { Name = "Tarife vergleichen" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task GasInCubicMetres_WithTheBillsFactor_IsConverted_AndSaysItCameFromTheBill()
    {
        var (_, session) = await OpenAsync(server, Gas(10.5m), _fullYear);
        await using var _ = session;
        var page = session.Page;

        await OpenDialogAsync(page);

        var dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog.GetByLabel("Diese Adresse wird geöffnet")).ToHaveValueAsync(
            "https://energie.check24.de/ergebnis/gas/?totalconsumption=10500&zipcode=12345");
        await Assertions.Expect(dialog).ToContainTextAsync("von der Gasrechnung");
        await Assertions.Expect(dialog.GetByText("Bitte prüfen")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task GasInCubicMetres_WithoutAFactor_UsesTenAndAsksToCheck()
    {
        var (_, session) = await OpenAsync(server, Gas(null), _fullYear);
        await using var _ = session;
        var page = session.Page;

        await OpenDialogAsync(page);

        var dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog.GetByLabel("Diese Adresse wird geöffnet")).ToHaveValueAsync(
            "https://energie.check24.de/ergebnis/gas/?totalconsumption=10000&zipcode=12345");
        await Assertions.Expect(dialog).ToContainTextAsync("Bitte prüfen");
        await Assertions.Expect(dialog).ToContainTextAsync("mit 10 kWh je m³, bitte prüfen");
    }

    [Fact]
    public async Task Water_SaysThereIsNoComparison_AndOffersNoLink()
    {
        var (_, session) = await OpenAsync(server, FakeContracts.Contract("Wasserwerk", CommodityDto.Water));
        await using var _ = session;
        var page = session.Page;

        await OpenDialogAsync(page);

        var dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog).ToContainTextAsync("Dafür gibt es keinen Vergleich.");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Link)).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task APartYear_IsNotTakenAsTheYearlyConsumption_TheDialogAsksForItByHand()
    {
        // The contract began in June 2025: the 1.800 kWh of that year cover seven months only.
        var contract = FakeContracts.Contract("Vattenfall", term: new ContractTermDto(new DateOnly(2025, 6, 1), 12, 12));
        var (_, session) = await OpenAsync(server, contract, [new(2025, 1800m, new MoneyDto(500m, "EUR"), false)]);
        await using var _ = session;
        var page = session.Page;

        await OpenDialogAsync(page);

        var dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog.GetByLabel("Jahresverbrauch")).ToHaveValueAsync(string.Empty);
        await Assertions.Expect(dialog).ToContainTextAsync("von Hand eintragen");
    }

    [Fact]
    public async Task WhenTheAddressesCannotBeRead_ThePostcodeIsEmpty_WithoutAnErrorMessage()
    {
        var (check, session) = await OpenAsync(server, FakeContracts.Contract("Vattenfall"), _fullYear, addressesStatus: 500);
        await using var _ = session;
        var page = session.Page;

        await OpenDialogAsync(page);

        var dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog.GetByLabel("Postleitzahl")).ToHaveValueAsync(string.Empty);
        await Assertions.Expect(dialog.Locator(".nmp-notice-error")).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator("main .live-region.form-error")).ToHaveTextAsync(string.Empty);
        Assert.Equal(1, check.AddressCalls);
    }

    [Fact]
    public async Task TheButtonInThePriceNotice_OpensTheSameDialog_AndFocusReturnsToIt()
    {
        var alert = new PriceAlertDto(Guid.NewGuid(), Guid.Empty, new DateOnly(2027, 4, 1), 0.30m, 0.33m, null, null, null, "EUR", null, null);
        var (_, session) = await OpenAsync(server, FakeContracts.Contract("Vattenfall"), _fullYear, alert: alert);
        await using var _ = session;
        var page = session.Page;
        var notice = page.Locator("main section").Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { Name = "Preis aktuell", Exact = true }) });
        var button = notice.GetByRole(AriaRole.Button, new() { Name = "Tarife vergleichen" });

        await button.ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Heading, new() { Name = "Tarife bei CHECK24 vergleichen" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(button).ToBeFocusedAsync();
    }
}
