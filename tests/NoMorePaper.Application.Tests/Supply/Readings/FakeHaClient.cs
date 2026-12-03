using NoMorePaper.Application.Supply.Readings.HomeAssistant;

namespace NoMorePaper.Application.Tests.Supply.Readings;

/// <summary>A Home Assistant that answers what a test sets; remembers the token it was asked with.</summary>
internal sealed class FakeHaClient : IHaClient
{
    public HaProbe Probe { get; set; } = new(HaSensorStatus.Connected, ["sensor.power_meter", "sensor.gas_meter"]);

    public HaSensorValue Value { get; set; } = new(HaSensorStatus.Connected, 1234.5m, "kWh");

    /// <summary>The sensors whose read throws, as a broken network stack or a bad answer would.</summary>
    public HashSet<string> Broken { get; } = [];

    public List<string> TokensSeen { get; } = [];

    public List<string> SensorsAsked { get; } = [];

    public Task<HaProbe> ListSensorsAsync(Uri baseAddress, string accessToken, CancellationToken cancellationToken)
    {
        TokensSeen.Add(accessToken);
        return Task.FromResult(Probe);
    }

    public Task<HaSensorValue> ReadAsync(Uri baseAddress, string accessToken, string sensor, CancellationToken cancellationToken)
    {
        TokensSeen.Add(accessToken);
        SensorsAsked.Add(sensor);
        if (Broken.Contains(sensor))
        {
            throw new IOException("connection reset");
        }

        return Task.FromResult(Value);
    }
}
