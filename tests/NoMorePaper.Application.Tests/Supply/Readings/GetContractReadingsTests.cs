using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Readings;
using Xunit;

namespace NoMorePaper.Application.Tests.Supply.Readings;

public sealed class GetContractReadingsTests
{
    private static readonly DateTimeOffset s_at = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly FakeReadingStore _store = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ListsTheLatestValuesNewestFirst_WithTheirStatus()
    {
        _store.Readings.Add(Reading.Record(_store.Meter.Id, new DateOnly(2026, 11, 1), 12510m, ReadingSource.Manual, null, s_at));
        _store.Readings.Add(Reading.Record(_store.Meter.Id, new DateOnly(2026, 11, 20), 12790m, ReadingSource.Invoice, Guid.CreateVersion7(), s_at));
        _store.Readings.Add(Reading.Record(_store.Meter.Id, new DateOnly(2026, 12, 1), 12785m, ReadingSource.HomeAssistant, null, s_at));

        var readings = await Get(_store.Owner).GetAsync(_store.Contract.Id, Ct);

        Assert.NotNull(readings);
        Assert.Equal(
            [new DateOnly(2026, 12, 1), new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 1)],
            readings.Recent.Select(row => row.Reading.Day));
        Assert.Equal(
            [ReadingStatus.Checked, ReadingStatus.Contradiction, ReadingStatus.Checked],
            readings.Recent.Select(row => row.Status));
        Assert.Equal(new DateOnly(2026, 12, 1), readings.Recent[1].ConflictDay);
    }

    [Fact]
    public async Task ShowsAtMostTenValues()
    {
        for (var i = 0; i < 14; i++)
        {
            _store.Readings.Add(Reading.Record(_store.Meter.Id, new DateOnly(2026, 11, 1).AddDays(i), 100m + i, ReadingSource.Manual, null, s_at));
        }

        Assert.Equal(GetContractReadings.RecentCount, (await Get(_store.Owner).GetAsync(_store.Contract.Id, Ct))!.Recent.Count);
    }

    [Fact]
    public async Task AnUnknownContract_IsNull() =>
        Assert.Null(await Get(_store.Owner).GetAsync(Guid.CreateVersion7(), Ct));

    private GetContractReadings Get(Guid account) => new(_store, new FakeCurrentAccount { Id = account });
}
