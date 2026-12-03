using Microsoft.Playwright;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;
using Xunit;

namespace NoMorePaper.UI.Tests.Readings;

/// <summary>The meter source page (Stitch 22h, M6 track E): Home Assistant, the sensor of each contract and the access keys.</summary>
public sealed class MeterSourcePageTests(ServerFixture server)
{
    public static TheoryData<string> Cultures() => new(SupportedCultures.All);

    private static ILocator Sensor(IPage page, Guid contractId) => page.Locator($"#ha-sensor-{contractId:N}");

    private static ILocator AssignButton(IPage page, Guid contractId) => page.Locator($"#ha-assign-{contractId:N}");

    private static async Task TestConnectionAsync(IPage page)
    {
        await page.Locator("#ha-test").ClickAsync();
        await Assertions.Expect(page.Locator(".ha-connection")).ToContainTextAsync("Verbindung");
    }

    [Fact]
    public async Task Save_StoresTheAddress_SaysSo_AndFocusStaysOnTheAddress()
    {
        var fake = new FakeHomeAssistant();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        var address = page.Locator("#ha-address");
        await address.FillAsync("https://ha.example.test:8123");

        await page.Locator("form.ha-form").GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();

        await Assertions.Expect(page.Locator(".read-note")).ToContainTextAsync("Home Assistant gespeichert.");
        await Assertions.Expect(address).ToBeFocusedAsync();
        Assert.Contains(fake.Calls, call => call.StartsWith("PUT home-assistant {", StringComparison.Ordinal) && call.Contains("ha.example.test", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ChoosingASensor_WithTheArrowKeys_StoresNothing_UntilTheAssignButtonIsPressed()
    {
        var fake = new FakeHomeAssistant();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        await TestConnectionAsync(page);
        var select = Sensor(page, FakeHomeAssistant.ElectricityId);

        await select.FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        await Assertions.Expect(select).ToHaveValueAsync("sensor.gas_zaehler");

        // Each arrow key fires a change event; none of them may store, announce or rebuild the select.
        Assert.DoesNotContain(fake.Calls, call => call.Contains("/mappings/", StringComparison.Ordinal));
        await Assertions.Expect(select).ToBeFocusedAsync();

        await AssignButton(page, FakeHomeAssistant.ElectricityId).ClickAsync();

        await Assertions.Expect(page.Locator(".read-note")).ToContainTextAsync("Sensor sensor.gas_zaehler zugeordnet.");
        Assert.Single(fake.Calls, call => call.Contains("/mappings/", StringComparison.Ordinal));
        Assert.Equal("sensor.gas_zaehler", fake.Source.Mappings.Single(mapping => mapping.ContractId == FakeHomeAssistant.ElectricityId).Sensor);
        await Assertions.Expect(AssignButton(page, FakeHomeAssistant.ElectricityId)).ToBeFocusedAsync();
    }

    [Fact]
    public async Task AssigningWithoutAChange_SendsNothing_AndSaysTheSensorIsUnchanged()
    {
        var fake = new FakeHomeAssistant();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await AssignButton(page, FakeHomeAssistant.ElectricityId).ClickAsync();

        await Assertions.Expect(page.Locator(".read-note")).ToContainTextAsync("Sensor unverändert.");
        Assert.DoesNotContain(fake.Calls, call => call.Contains("/mappings/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ARefusedSensor_IsSaid_ShowsWhatIsStored_AndFocusGoesBackToTheSelect()
    {
        var fake = new FakeHomeAssistant { MappingStatus = 400 };
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;
        await TestConnectionAsync(page);
        var select = Sensor(page, FakeHomeAssistant.GasId);
        await select.SelectOptionAsync("sensor.gas_zaehler");

        await AssignButton(page, FakeHomeAssistant.GasId).ClickAsync();

        await Assertions.Expect(page.Locator(".ha-card .form-error")).ToContainTextAsync("Dieser Sensor ist nicht erlaubt");
        await Assertions.Expect(Sensor(page, FakeHomeAssistant.GasId)).ToBeFocusedAsync();
        await Assertions.Expect(Sensor(page, FakeHomeAssistant.GasId)).ToHaveValueAsync(string.Empty);
    }

    [Fact]
    public async Task Disconnect_AsksFirst_ThenRemovesTheConnection_AndFocusGoesToTheAddress()
    {
        var fake = new FakeHomeAssistant();
        await using var session = await fake.OpenAsync(server);
        var page = session.Page;

        await page.Locator("#ha-disconnect").ClickAsync();
        var question = page.Locator(".nmp-confirm");
        await Assertions.Expect(question.GetByRole(AriaRole.Heading)).ToBeFocusedAsync();
        Assert.Empty(fake.Calls);

        await question.GetByRole(AriaRole.Button, new() { Name = "Verbindung entfernen" }).ClickAsync();

        await Assertions.Expect(page.Locator(".read-note")).ToContainTextAsync("Verbindung zu Home Assistant entfernt.");
        await Assertions.Expect(page.Locator("#ha-address")).ToBeFocusedAsync();
        Assert.Contains("DELETE home-assistant", fake.Calls);
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public async Task ThePage_HasNoAxeViolations_BeforeAndAfterTheTestAndWithTheDisconnectQuestion(string culture)
    {
        var fake = new FakeHomeAssistant();
        await using var session = await fake.OpenAsync(server, culture);
        var page = session.Page;
        await Assertions.Expect(page.Locator("table.ha-table")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(page);

        await page.Locator("#ha-test").ClickAsync();
        await Assertions.Expect(page.Locator(".ha-connection")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(page);

        await page.Locator("#ha-disconnect").ClickAsync();
        await Assertions.Expect(page.Locator(".nmp-confirm")).ToBeVisibleAsync();
        await AxeCheck.NoViolationsAsync(page);
    }
}
