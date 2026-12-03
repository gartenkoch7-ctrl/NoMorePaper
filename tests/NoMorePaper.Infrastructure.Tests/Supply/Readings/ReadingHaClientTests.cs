using System.Net;
using NoMorePaper.Application.Supply.Readings.HomeAssistant;
using NoMorePaper.Infrastructure.HomeAssistant;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Supply.Readings;

/// <summary>The Home Assistant REST client against a stub: what it asks, what it keeps, how failures read.</summary>
public sealed class ReadingHaClientTests
{
    private const string Token = "geheimes-token";

    private static readonly Uri s_base = new("http://ha.local:8123/ha");

    private readonly RecordingLogger<ReadingHaClient> _log = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ListSensors_AsksWithTheBearerToken_AndKeepsOnlySensorsWithANumber()
    {
        var handler = new StubHaHandler(_ => StubHaHandler.Json(
            """
            [
              {"entity_id":"sensor.power_meter","state":"1234.5","attributes":{"unit_of_measurement":"kWh"}},
              {"entity_id":"sensor.broken","state":"unavailable","attributes":{}},
              {"entity_id":"light.kitchen","state":"on","attributes":{}},
              {"entity_id":"sensor.gas_meter","state":"88.25","attributes":{}}
            ]
            """));

        var probe = await Client(handler).ListSensorsAsync(s_base, Token, Ct);

        Assert.Equal(HaSensorStatus.Connected, probe.Status);
        Assert.Equal(["sensor.gas_meter", "sensor.power_meter"], probe.Sensors);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(("http://ha.local:8123/ha/api/states", "Bearer " + Token), (request.Url.ToString(), request.Authorization));
    }

    [Fact]
    public async Task Read_GivesTheNumberAndItsUnit()
    {
        var handler = new StubHaHandler(_ => StubHaHandler.Json("""{"entity_id":"sensor.power_meter","state":"12874.3","attributes":{"unit_of_measurement":"kWh"}}"""));

        var value = await Client(handler).ReadAsync(s_base, Token, "sensor.power_meter", Ct);

        Assert.Equal(new HaSensorValue(HaSensorStatus.Connected, 12874.3m, "kWh"), value);
        Assert.Equal("http://ha.local:8123/ha/api/states/sensor.power_meter", Assert.Single(handler.Requests).Url.ToString());
    }

    [Theory]
    [InlineData("unavailable")]
    [InlineData("unknown")]
    [InlineData("zwölf")]
    public async Task Read_OfAStateThatIsNoNumber_IsNotANumber(string state)
    {
        var handler = new StubHaHandler(_ => StubHaHandler.Json("{\"state\":\"" + state + "\",\"attributes\":{}}"));

        Assert.Equal(HaSensorStatus.NotANumber, (await Client(handler).ReadAsync(s_base, Token, "sensor.x", Ct)).Status);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, HaSensorStatus.Rejected)]
    [InlineData(HttpStatusCode.Forbidden, HaSensorStatus.Rejected)]
    [InlineData(HttpStatusCode.NotFound, HaSensorStatus.SensorMissing)]
    [InlineData(HttpStatusCode.InternalServerError, HaSensorStatus.Unreachable)]
    [InlineData(HttpStatusCode.Found, HaSensorStatus.Unreachable)]
    public async Task Read_MapsTheStatusCode(HttpStatusCode code, HaSensorStatus expected)
    {
        var handler = new StubHaHandler(_ => new HttpResponseMessage(code));

        Assert.Equal(expected, (await Client(handler).ReadAsync(s_base, Token, "sensor.x", Ct)).Status);
    }

    [Fact]
    public async Task ANotFoundList_MeansTheAddressIsNoHomeAssistant() =>
        Assert.Equal(HaSensorStatus.Unreachable, (await Client(new StubHaHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound))).ListSensorsAsync(s_base, Token, Ct)).Status);

    [Fact]
    public async Task ANetworkFailure_IsUnreachable_AndNothingIsLoggedButFixedWords()
    {
        var handler = new StubHaHandler(_ => throw new HttpRequestException("kein Weg nach http://ha.local:8123 mit " + Token));

        var probe = await Client(handler).ListSensorsAsync(s_base, Token, Ct);

        Assert.Equal(HaSensorStatus.Unreachable, probe.Status);
        Assert.Equal([3490], _log.EventIds);
        Assert.All(_log.Messages, message => Assert.DoesNotContain(Token, message, StringComparison.Ordinal));
        Assert.All(_log.Messages, message => Assert.DoesNotContain("ha.local", message, StringComparison.Ordinal));
    }

    [Fact]
    public async Task AnAnswerThatIsNoList_IsUnreachable() =>
        Assert.Equal(HaSensorStatus.Unreachable, (await Client(new StubHaHandler(_ => StubHaHandler.Json("{\"a\":1}"))).ListSensorsAsync(s_base, Token, Ct)).Status);

    [Fact]
    public async Task ASensorThatIsNoEntityId_IsNeverAsked()
    {
        var handler = new StubHaHandler(_ => StubHaHandler.Json("{}"));

        Assert.Equal(HaSensorStatus.SensorMissing, (await Client(handler).ReadAsync(s_base, Token, "../config", Ct)).Status);
        Assert.Empty(handler.Requests);
    }

    private ReadingHaClient Client(StubHaHandler handler) => new(new HttpClient(handler, disposeHandler: true), _log);
}
