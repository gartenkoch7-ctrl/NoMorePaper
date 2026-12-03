using NoMorePaper.Application.Security;
using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Application.Supply.Readings.HomeAssistant;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Application.Tests.Calendar;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Supply.Readings;

/// <summary>Home Assistant as a meter source (ADR-0029, way 2): settings, secret, test and the daily fetch with a fake Home Assistant.</summary>
public sealed class HaSourceTests
{
    private const string Token = "eyJ.geheim-token.abc";

    private static readonly DateTimeOffset s_now = new(2026, 12, 3, 23, 5, 0, TimeSpan.Zero);
    private static readonly DateOnly s_day = new(2026, 12, 3);

    private readonly FakeReadingStore _readings = new();
    private readonly FakeHaSourceStore _sources;
    private readonly FakeHaClient _client = new();
    private readonly PlainSecrets _protector = new();
    private readonly FakeCurrentAccount _current = new();
    private readonly RecordingLogger<SaveHaSource> _log = new();

    public HaSourceTests()
    {
        _sources = new FakeHaSourceStore(_readings);
        _current.Id = _readings.Owner;
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Save_StoresTheTokenEncrypted_AndNeverLogsIt()
    {
        var outcome = await Save().SaveAsync("http://homeassistant.local:8123/", Token, Ct);

        Assert.Equal(HaSaveOutcome.Saved, outcome);
        var stored = _sources.Sources[_current.Id];
        Assert.Equal("http://homeassistant.local:8123", stored.Address);
        Assert.NotEqual(System.Text.Encoding.UTF8.GetBytes(Token), stored.Token);
        Assert.Equal(Token, new HaSourceSecrets(_protector).Read(stored.Token));
        Assert.All(_log.Messages, message => Assert.DoesNotContain(Token, message, StringComparison.Ordinal));
        Assert.Equal([6220], _log.EventIds);
    }

    [Fact]
    public async Task Save_WithoutAToken_KeepsTheStoredOne_ButANewSourceNeedsOne()
    {
        Assert.Equal(HaSaveOutcome.TokenRequired, await Save().SaveAsync("http://ha.local:8123", null, Ct));

        await Save().SaveAsync("http://ha.local:8123", Token, Ct);
        var before = _sources.Sources[_current.Id].Token;
        Assert.Equal(HaSaveOutcome.Saved, await Save().SaveAsync("http://HA.local:8123/sub/", "  ", Ct));

        Assert.Equal(("http://ha.local:8123/sub", before), _sources.Sources[_current.Id]);
    }

    [Theory]
    [InlineData("http://ha2.local:8123")]
    [InlineData("https://ha.local:8123")]
    [InlineData("http://ha.local:9000")]
    public async Task Save_WithoutAToken_NeverSendsTheStoredOneToAnotherHost(string address)
    {
        await Save().SaveAsync("http://ha.local:8123", Token, Ct);
        var before = _sources.Sources[_current.Id];

        Assert.Equal(HaSaveOutcome.TokenRequired, await Save().SaveAsync(address, null, Ct));
        Assert.Equal(before, _sources.Sources[_current.Id]);
    }

    [Theory]
    [InlineData("nicht-eine-adresse", Token, HaSaveOutcome.InvalidAddress)]
    [InlineData("http://ha.local", "mit leerzeichen", HaSaveOutcome.InvalidToken)]
    public async Task Save_RefusesAnInvalidAddressOrToken(string address, string token, HaSaveOutcome expected)
    {
        Assert.Equal(expected, await Save().SaveAsync(address, token, Ct));
        Assert.Empty(_sources.Sources);
    }

    [Fact]
    public async Task Save_ForARemovedAccount_StoresNothing()
    {
        _current.Exists = false;

        Assert.Equal(HaSaveOutcome.AccountGone, await Save().SaveAsync("http://ha.local", Token, Ct));
        Assert.Empty(_sources.Sources);
    }

    [Fact]
    public async Task AMapping_NeedsASource_AValidSensor_AndAVisibleContract()
    {
        var set = new SetHaMapping(_sources, _current, new RecordingLogger<SetHaMapping>());
        Assert.Equal(HaMappingOutcome.NoSource, await set.SetAsync(_readings.Contract.Id, "sensor.power_meter", Ct));

        await Save().SaveAsync("http://ha.local", Token, Ct);
        Assert.Equal(HaMappingOutcome.InvalidSensor, await set.SetAsync(_readings.Contract.Id, "light.kitchen", Ct));
        Assert.Equal(HaMappingOutcome.NotFound, await set.SetAsync(Guid.CreateVersion7(), "sensor.power_meter", Ct));
        Assert.Equal(HaMappingOutcome.Saved, await set.SetAsync(_readings.Contract.Id, "sensor.power_meter", Ct));
        Assert.Equal("sensor.power_meter", _sources.Sensor);

        Assert.Equal(HaMappingOutcome.Saved, await set.SetAsync(_readings.Contract.Id, "  ", Ct));
        Assert.Null(_sources.Sensor);
    }

    [Fact]
    public async Task Get_ShowsTheAddress_ButOnlyWhetherATokenIsStored()
    {
        await Save().SaveAsync("http://ha.local:8123", Token, Ct);

        var view = await new GetHaSource(_sources, _current).GetAsync(Ct);

        Assert.Equal(("http://ha.local:8123", true), (view.BaseAddress, view.HasToken));
        Assert.Single(view.Mappings);
        Assert.DoesNotContain(Token, view.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Test_ListsSensors_AndRecordsTheStatusOfTheAssignedOne()
    {
        await Save().SaveAsync("http://ha.local", Token, Ct);
        _sources.Sensor = "sensor.power_meter";
        _sources.SensorAccount = _current.Id;

        var result = await Tester().TestAsync(Ct);

        Assert.Equal(HaSensorStatus.Connected, result!.Connection);
        Assert.Equal(["sensor.power_meter", "sensor.gas_meter"], result.Sensors);
        Assert.Equal(HaSensorStatus.Connected, result.Mappings[_readings.Contract.Id]);
        Assert.Equal(HaSensorStatus.Connected, _sources.Status);
        Assert.All(_client.TokensSeen, token => Assert.Equal(Token, token));
        Assert.Empty(_readings.Readings);
    }

    [Fact]
    public async Task Test_WithoutAConnection_FailsEverySensorTheSameWay_AndWithoutASourceIsNull()
    {
        Assert.Null(await Tester().TestAsync(Ct));

        await Save().SaveAsync("http://ha.local", Token, Ct);
        _sources.Sensor = "sensor.power_meter";
        _sources.SensorAccount = _current.Id;
        _client.Probe = new HaProbe(HaSensorStatus.Rejected, []);

        var result = await Tester().TestAsync(Ct);

        Assert.Equal(HaSensorStatus.Rejected, result!.Connection);
        Assert.Equal(HaSensorStatus.Rejected, result.Mappings[_readings.Contract.Id]);
        Assert.Empty(_client.SensorsAsked);
    }

    [Fact]
    public async Task Test_WithAnUnreadableToken_SaysSo()
    {
        await Save().SaveAsync("http://ha.local", Token, Ct);
        var other = new TestHaSource(_sources, _client, new HaSourceSecrets(new BrokenSecrets()), _current, new FixedClock(s_now), new RecordingLogger<TestHaSource>());

        Assert.Equal(HaSensorStatus.TokenUnreadable, (await other.TestAsync(Ct))!.Connection);
        Assert.Empty(_client.TokensSeen);
    }

    [Fact]
    public async Task ThePoll_StoresTheValueAsTheDaysValue_FromHomeAssistant_AndConvertsTheUnit()
    {
        await Prepare();
        _client.Value = new HaSensorValue(HaSensorStatus.Connected, 1234500m, "Wh");

        var (recorded, failed) = await Poller().RunAsync(s_day, Ct);

        Assert.Equal((1, 0), (recorded, failed));
        var stored = Assert.Single(_readings.Readings);
        Assert.Equal((s_day, 1234.5m, ReadingSource.HomeAssistant), (stored.Day, stored.Value, stored.Source));
        Assert.Equal(HaSensorStatus.Connected, _sources.Status);
        Assert.Equal(["sensor.power_meter"], _client.SensorsAsked);

        // A second fetch of the day replaces the first: the day keeps the last value.
        _client.Value = new HaSensorValue(HaSensorStatus.Connected, 1240m, "kWh");
        await Poller().RunAsync(s_day, Ct);
        Assert.Equal(1240m, Assert.Single(_readings.Readings).Value);
    }

    [Theory]
    [InlineData(HaSensorStatus.Unreachable)]
    [InlineData(HaSensorStatus.Rejected)]
    [InlineData(HaSensorStatus.SensorMissing)]
    [InlineData(HaSensorStatus.NotANumber)]
    public async Task ThePoll_CountsAFailingSensor_RecordsItsStatus_AndStoresNothing(HaSensorStatus status)
    {
        await Prepare();
        _client.Value = new HaSensorValue(status, null, null);

        Assert.Equal((0, 1), await Poller().RunAsync(s_day, Ct));
        Assert.Empty(_readings.Readings);
        Assert.Equal(status, _sources.Status);
    }

    [Fact]
    public async Task ThePoll_SurvivesASensorThatThrows_AndCountsItAsFailed()
    {
        await Prepare();
        _client.Broken.Add("sensor.power_meter");

        Assert.Equal((0, 1), await Poller().RunAsync(s_day, Ct));
        Assert.Equal(HaSensorStatus.Unreachable, _sources.Status);
    }

    [Fact]
    public async Task ThePoll_RefusesAUnitThatDoesNotFit_AndAnUnreadableToken()
    {
        await Prepare();
        _client.Value = new HaSensorValue(HaSensorStatus.Connected, 21m, "°C");
        Assert.Equal((0, 1), await Poller().RunAsync(s_day, Ct));
        Assert.Equal(HaSensorStatus.NotANumber, _sources.Status);

        var broken = new PollHaReadings(
            _sources, _client, new HaSourceSecrets(new BrokenSecrets()), new RecordReading(_readings, new FakeDocumentTextReader(), new FixedClock(s_now), new RecordingLogger<RecordReading>()),
            new FixedClock(s_now), new RecordingLogger<PollHaReadings>());
        Assert.Equal((0, 1), await broken.RunAsync(s_day, Ct));
        Assert.Equal(HaSensorStatus.TokenUnreadable, _sources.Status);
    }

    [Fact]
    public async Task ThePoll_WithoutAssignedSensors_AsksHomeAssistantNothing()
    {
        await Save().SaveAsync("http://ha.local", Token, Ct);

        Assert.Equal((0, 0), await Poller().RunAsync(s_day, Ct));
        Assert.Empty(_client.SensorsAsked);
    }

    private async Task Prepare()
    {
        await Save().SaveAsync("http://ha.local", Token, Ct);
        _sources.Sensor = "sensor.power_meter";
        _sources.SensorAccount = _current.Id;
    }

    private SaveHaSource Save() => new(_sources, new HaSourceSecrets(_protector), _current, new FixedClock(s_now), _log);

    private TestHaSource Tester() =>
        new(_sources, _client, new HaSourceSecrets(_protector), _current, new FixedClock(s_now), new RecordingLogger<TestHaSource>());

    private PollHaReadings Poller() => new(
        _sources, _client, new HaSourceSecrets(_protector),
        new RecordReading(_readings, new FakeDocumentTextReader(), new FixedClock(s_now), new RecordingLogger<RecordReading>()),
        new FixedClock(s_now), new RecordingLogger<PollHaReadings>());

    private sealed class BrokenSecrets : ISecretProtector
    {
        public byte[] Protect(string purpose, string secret) => [];

        public string Unprotect(string purpose, byte[] data) => throw new SecretUnreadableException("Key gone.");
    }
}
