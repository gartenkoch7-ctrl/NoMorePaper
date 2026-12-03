using NoMorePaper.Application.Supply.Readings.HomeAssistant;

namespace NoMorePaper.Server.Tests.Supply.Readings;

/// <summary>A Home Assistant that answers what a test sets; remembers the token it was asked with.</summary>
internal sealed class FakeHaClient : IHaClient
{
    public HaProbe Probe { get; set; } = new(HaSensorStatus.Connected, ["sensor.gas_meter", "sensor.power_meter"]);

    public HaSensorValue Value { get; set; } = new(HaSensorStatus.Connected, 1234.5m, "kWh");

    public List<string> TokensSeen { get; } = [];

    public Task<HaProbe> ListSensorsAsync(Uri baseAddress, string accessToken, CancellationToken cancellationToken)
    {
        TokensSeen.Add(accessToken);
        return Task.FromResult(Probe);
    }

    public Task<HaSensorValue> ReadAsync(Uri baseAddress, string accessToken, string sensor, CancellationToken cancellationToken)
    {
        TokensSeen.Add(accessToken);
        return Task.FromResult(Value);
    }
}
