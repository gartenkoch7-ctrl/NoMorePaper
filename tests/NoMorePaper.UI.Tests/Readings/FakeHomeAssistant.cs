using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.UI.Tests.Accounts;
using NoMorePaper.UI.Tests.Hosting;
using NoMorePaper.Web.Client.Localization;

namespace NoMorePaper.UI.Tests.Readings;

/// <summary>
/// An in-browser stand-in for the Home Assistant source (M6 track E) with the access keys behind it: address and token, one
/// mapping row per contract, the connection test and the disconnect. It records the changing calls, so a test sees how many
/// the page really sent (one per "Zuordnen", not one per arrow key).
/// </summary>
internal sealed class FakeHomeAssistant
{
    public static readonly Guid ElectricityId = Guid.NewGuid();
    public static readonly Guid GasId = Guid.NewGuid();

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    private static readonly object _invalidSensor = new { errors = new { sensor = new[] { "invalid" } } };
    private readonly FakeApiTokens _tokens = FakeApiTokens.Sample();
    private HaSourceDto _source = new("http://homeassistant.local:8123", true,
    [
        new(ElectricityId, "Vattenfall", CommodityDto.Electricity, null, HaSensorStatusDto.NotChecked, null),
        new(GasId, "Erdgas Süd", CommodityDto.Gas, null, HaSensorStatusDto.NotChecked, null),
    ]);

    public string[] Sensors { get; } = ["sensor.strom_zaehler", "sensor.gas_zaehler"];

    /// <summary>The changing calls as "METHOD path" followed by the body when there is one.</summary>
    public List<string> Calls { get; } = [];

    /// <summary>Answer of the mapping call; 200 applies it, 400 refuses the sensor.</summary>
    public int MappingStatus { get; set; } = 200;

    public HaSourceDto Source => _source;

    public async Task<BrowserSession> OpenAsync(ServerFixture server, string culture = SupportedCultures.German)
    {
        var accounts = new FakeAccounts();
        return await server.OpenAsync("/einstellungen/zaehlerquelle", culture, signedIn: true, prepare: async page =>
        {
            await accounts.InstallAsync(page, signedIn: true);
            await _tokens.InstallAsync(page);
            await page.RouteAsync(new Regex(@"/api/readings/home-assistant(/.*)?$"), HandleAsync);
        });
    }

    private Task HandleAsync(IRoute route)
    {
        var request = route.Request;
        var path = new Uri(request.Url).AbsolutePath;
        if (request.Method != "GET")
        {
            Calls.Add($"{request.Method} {path[path.IndexOf("home-assistant", StringComparison.Ordinal)..]} {request.PostData}".TrimEnd());
        }

        switch (request.Method, path.EndsWith("/test", StringComparison.Ordinal), path.Contains("/mappings/", StringComparison.Ordinal))
        {
            case ("GET", _, _):
                return JsonAsync(route, 200, _source);
            case ("PUT", _, true):
                return MapAsync(route, Guid.Parse(path[(path.LastIndexOf('/') + 1)..]), request.PostData!);
            case ("PUT", _, false):
                var save = JsonSerializer.Deserialize<HaSourceSaveDto>(request.PostData!, _json)!;
                _source = _source with { Address = save.Address, HasToken = _source.HasToken || save.AccessToken is not null };
                return route.FulfillAsync(new RouteFulfillOptions { Status = 204 });
            case ("POST", true, _):
                var statuses = _source.Mappings.Select(mapping => new HaMappingStatusDto(mapping.ContractId, mapping.Sensor is null ? HaSensorStatusDto.NotChecked : HaSensorStatusDto.Connected));
                return JsonAsync(route, 200, new HaTestResultDto(HaSensorStatusDto.Connected, Sensors, [.. statuses]));
            default:
                _source = new HaSourceDto(null, false, [.. _source.Mappings.Select(mapping => mapping with { Sensor = null })]);
                return route.FulfillAsync(new RouteFulfillOptions { Status = 204 });
        }
    }

    private Task MapAsync(IRoute route, Guid contractId, string body)
    {
        if (MappingStatus != 200)
        {
            return JsonAsync(route, MappingStatus, _invalidSensor);
        }

        var sensor = JsonSerializer.Deserialize<HaMappingSaveDto>(body, _json)!.Sensor;
        _source = _source with { Mappings = [.. _source.Mappings.Select(mapping => mapping.ContractId == contractId ? mapping with { Sensor = sensor } : mapping)] };
        return route.FulfillAsync(new RouteFulfillOptions { Status = 204 });
    }

    private static Task JsonAsync(IRoute route, int status, object body) => route.FulfillAsync(new RouteFulfillOptions
    {
        Status = status,
        ContentType = status >= 400 ? "application/problem+json" : "application/json",
        Body = JsonSerializer.Serialize(body, _json),
    });
}
