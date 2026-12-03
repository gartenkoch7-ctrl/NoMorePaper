using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Readings;
using Xunit;

namespace NoMorePaper.Application.Tests.Supply.Readings;

/// <summary>Storing a meter value (ADR-0029): one value per day, source order, conflicts, odd values.</summary>
public sealed class RecordReadingTests
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly s_today = new(2026, 12, 3);

    private readonly FakeReadingStore _store = new();
    private readonly FakeDocumentTextReader _documents = new();
    private readonly RecordingLogger<RecordReading> _log = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ReaderScope Owner => new(_store.Owner, IncludePrivate: true);

    [Fact]
    public async Task AFirstValue_IsAdded_AsConfirmedWhenByHand()
    {
        var result = await Record(new ReadingEntry(s_today, 1000m, ReadingSource.Manual));

        Assert.Equal(RecordOutcome.Added, result.Outcome);
        var stored = Assert.Single(_store.Readings);
        Assert.Equal((s_today, 1000m, ReadingSource.Manual, false), (stored.Day, stored.Value, stored.Source, stored.NeedsReview));
        Assert.Equal([6200], _log.EventIds);
        Assert.DoesNotContain("1000", Assert.Single(_log.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASecondValueOfTheSameDay_ReplacesIt_WhenTheSourceIsTheSameOrStronger()
    {
        await Record(new ReadingEntry(s_today, 1000m, ReadingSource.HomeAssistant));

        var again = await Record(new ReadingEntry(s_today, 1004.5m, ReadingSource.HomeAssistant));
        var byHand = await Record(new ReadingEntry(s_today, 1005m, ReadingSource.Manual));

        Assert.Equal([RecordOutcome.Replaced, RecordOutcome.Replaced], [again.Outcome, byHand.Outcome]);
        var stored = Assert.Single(_store.Readings);
        Assert.Equal((1005m, ReadingSource.Manual), (stored.Value, stored.Source));
    }

    [Fact]
    public async Task AWeakerSourceDoesNotReplace_AndAMuchDifferentValueMarksTheStoredOne()
    {
        await Record(new ReadingEntry(s_today, 12874m, ReadingSource.Manual));

        var near = await Record(new ReadingEntry(s_today, 12874.5m, ReadingSource.HomeAssistant));
        Assert.Equal((RecordOutcome.Kept, false), (near.Outcome, near.Conflict));
        Assert.False(_store.Readings[0].NeedsReview);

        var far = await Record(new ReadingEntry(s_today, 12790m, ReadingSource.HomeAssistant));
        Assert.Equal((RecordOutcome.Kept, true), (far.Outcome, far.Conflict));
        Assert.True(_store.Readings[0].NeedsReview);
        Assert.Equal(12874m, _store.Readings[0].Value);
    }

    [Fact]
    public async Task AStrongerSourceThatDiffersMuch_ReplacesAndMarksToCheck()
    {
        await Record(new ReadingEntry(s_today, 12790m, ReadingSource.HomeAssistant));

        var result = await Record(new ReadingEntry(s_today, 12874m, ReadingSource.Manual, ConfirmedUnusual: true));

        Assert.Equal((RecordOutcome.Replaced, true), (result.Outcome, result.Conflict));
        Assert.True(_store.Readings[0].NeedsReview);
    }

    [Fact]
    public async Task AnOddValueByAPerson_IsAskedBack_AndStoredOnceConfirmed()
    {
        await Record(new ReadingEntry(s_today.AddDays(-10), 1000m, ReadingSource.Manual));

        var asked = await Record(new ReadingEntry(s_today, 900m, ReadingSource.Manual));
        Assert.Equal(RecordOutcome.NeedsConfirmation, asked.Outcome);
        Assert.Equal(PlausibilityKind.LowerThanEarlier, asked.Finding!.Kind);
        Assert.Single(_store.Readings);
        Assert.Contains(6202, _log.EventIds);

        var confirmed = await Record(new ReadingEntry(s_today, 900m, ReadingSource.Manual, ConfirmedUnusual: true));
        Assert.Equal(RecordOutcome.Added, confirmed.Outcome);
        Assert.Equal(2, _store.Readings.Count);
    }

    [Fact]
    public async Task AnOddValueFromHomeAssistant_IsStoredAndMarkedToCheck_WithoutAskingAnybody()
    {
        await Record(new ReadingEntry(s_today.AddDays(-10), 1000m, ReadingSource.Manual));

        var result = await Record(new ReadingEntry(s_today, 900m, ReadingSource.HomeAssistant));

        Assert.Equal(RecordOutcome.Added, result.Outcome);
        Assert.True(_store.Readings.Single(reading => reading.Day == s_today).NeedsReview);
    }

    [Fact]
    public async Task AnOddHomeAssistantValue_ThatReplacesTheDaysValue_IsMarkedToCheckToo()
    {
        await Record(new ReadingEntry(s_today.AddDays(-10), 1000m, ReadingSource.Manual));
        await Record(new ReadingEntry(s_today, 1010m, ReadingSource.HomeAssistant));
        Assert.False(_store.Readings.Single(reading => reading.Day == s_today).NeedsReview);

        var result = await Record(new ReadingEntry(s_today, 900m, ReadingSource.HomeAssistant));

        Assert.Equal(RecordOutcome.Replaced, result.Outcome);
        Assert.True(_store.Readings.Single(reading => reading.Day == s_today).NeedsReview);
    }

    [Fact]
    public async Task AWeakerValueThatDiffersMuch_NeverMarksACheckedBillsRow()
    {
        var bill = Reading.Record(_store.Meter.Id, s_today, 12874m, ReadingSource.Invoice, Guid.CreateVersion7(), s_now);
        bill.Confirm();
        _store.Readings.Add(bill);

        var result = await Record(new ReadingEntry(s_today, 12790m, ReadingSource.HomeAssistant));

        Assert.Equal((RecordOutcome.Kept, true), (result.Outcome, result.Conflict));
        Assert.False(bill.NeedsReview);
    }

    [Theory]
    [InlineData("-1", 0, RecordOutcome.InvalidValue)]
    [InlineData("1.0005", 0, RecordOutcome.InvalidValue)]
    [InlineData("1000000000", 0, RecordOutcome.InvalidValue)]
    [InlineData("5", 2, RecordOutcome.InvalidDay)]
    [InlineData("5", -9999, RecordOutcome.InvalidDay)]
    public async Task InvalidValuesAndDays_AreRefused_AndNothingIsStored(string value, int dayOffset, RecordOutcome expected)
    {
        var entry = new ReadingEntry(s_today.AddDays(dayOffset), decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture), ReadingSource.Manual);

        Assert.Equal(expected, (await Record(entry)).Outcome);
        Assert.Empty(_store.Readings);
        Assert.Equal([6201], _log.EventIds);
    }

    [Fact]
    public async Task Tomorrow_IsAllowed_ForTheTimeZoneOfHomeAssistant() =>
        Assert.Equal(RecordOutcome.Added, (await Record(new ReadingEntry(s_today.AddDays(1), 5m, ReadingSource.HomeAssistant))).Outcome);

    [Fact]
    public async Task AnUnknownOrInvisibleMeter_IsNotFound()
    {
        var other = new ReaderScope(Guid.CreateVersion7(), IncludePrivate: true);
        var unknown = await Create().ForMeterAsync(Guid.CreateVersion7(), Owner, new ReadingEntry(s_today, 5m, ReadingSource.HomeAssistant), Ct);
        Assert.Equal(RecordOutcome.MeterNotFound, unknown.Outcome);

        // A shared contract is visible to the household; a private one only to its owner.
        Assert.Equal(RecordOutcome.Added, (await Create().ForMeterAsync(_store.Meter.Id, other, new ReadingEntry(s_today, 5m, ReadingSource.HomeAssistant), Ct)).Outcome);
        _store.Readings.Clear();
        _store.Contract.SetPrivate(true, s_now);
        Assert.Equal(RecordOutcome.MeterNotFound, (await Create().ForMeterAsync(_store.Meter.Id, other, new ReadingEntry(s_today, 5m, ReadingSource.HomeAssistant), Ct)).Outcome);
        Assert.Equal(RecordOutcome.Added, (await Create().ForMeterAsync(_store.Meter.Id, Owner, new ReadingEntry(s_today, 5m, ReadingSource.HomeAssistant), Ct)).Outcome);
    }

    [Fact]
    public async Task APhoto_NeedsAVisibleDocument_AndKeepsItsId()
    {
        var photo = Guid.CreateVersion7();
        var missing = await Record(new ReadingEntry(s_today, 5m, ReadingSource.Photo, photo));
        Assert.Equal(RecordOutcome.DocumentNotFound, missing.Outcome);

        _documents.Texts[photo] = "00005";
        var stored = await Record(new ReadingEntry(s_today, 5m, ReadingSource.Photo, photo));
        Assert.Equal(RecordOutcome.Added, stored.Outcome);
        Assert.Equal(photo, stored.Reading!.DocumentId);
    }

    [Fact]
    public async Task ADocumentIdIsIgnored_ForAValueByHand()
    {
        var result = await Record(new ReadingEntry(s_today, 5m, ReadingSource.Manual, Guid.CreateVersion7()));

        Assert.Null(result.Reading!.DocumentId);
    }

    [Fact]
    public async Task AParallelWriterOfTheSameDay_IsHandledByOneRetry()
    {
        _store.LoseNextSave = true;

        var result = await Record(new ReadingEntry(s_today, 5m, ReadingSource.Manual));

        Assert.Equal(RecordOutcome.Added, result.Outcome);
        Assert.Contains(6203, _log.EventIds);
        Assert.Single(_store.Readings);
    }

    private Task<RecordResult> Record(ReadingEntry entry) => Create().ForContractAsync(_store.Contract.Id, Owner, entry, Ct);

    private RecordReading Create() => new(_store, _documents, new FixedClock(s_now), _log);
}
