using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Documents;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Analysis;
using NoMorePaper.Domain.Supply.Readings;

namespace NoMorePaper.Application.Supply.Readings;

/// <summary>
/// Stores a meter value of a contract (ADR-0029): one value per meter and day. A second value for the day replaces it
/// when it comes from the same or a stronger source (Manual › Invoice › Photo › HomeAssistant); two sources that differ
/// by more than a day's consumption mark the stored value "to be checked" (<see cref="ReadingConflict"/>). A value that
/// looks odd (<see cref="ReadingPlausibility"/>) is first asked back from a person; sources without one (Home
/// Assistant) are stored and marked "to be checked" instead. The same use case serves the form, the meter photo,
/// <c>POST /api/v1/readings</c> and the Home Assistant poller.
/// </summary>
public sealed class RecordReading(IReadingStore store, IDocumentTextReader documents, TimeProvider clock, ILogger<RecordReading> logger)
{
    /// <summary>The earliest day a value may have.</summary>
    public static readonly DateOnly EarliestDay = new(2000, 1, 1);

    /// <summary>Stores a value for the meter of a contract.</summary>
    public async Task<RecordResult> ForContractAsync(Guid contractId, ReaderScope who, ReadingEntry entry, CancellationToken cancellationToken) =>
        await RecordAsync(() => store.FindByContractAsync(contractId, who, cancellationToken), who, entry, cancellationToken).ConfigureAwait(false);

    /// <summary>Stores a value for a meter, as <c>POST /api/v1/readings</c> and the poller name it.</summary>
    public async Task<RecordResult> ForMeterAsync(Guid meterId, ReaderScope who, ReadingEntry entry, CancellationToken cancellationToken) =>
        await RecordAsync(() => store.FindByMeterAsync(meterId, who, cancellationToken), who, entry, cancellationToken).ConfigureAwait(false);

    private async Task<RecordResult> RecordAsync(
        Func<Task<ContractMeter?>> find, ReaderScope who, ReadingEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (await find().ConfigureAwait(false) is not { } target)
        {
            return Refused(entry, RecordOutcome.MeterNotFound);
        }

        if (!IsValidValue(entry.Value))
        {
            return Refused(entry, RecordOutcome.InvalidValue);
        }

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

        // One day ahead: Home Assistant's local day may already be tomorrow in UTC.
        if (entry.Day > today.AddDays(1) || entry.Day < EarliestDay)
        {
            return Refused(entry, RecordOutcome.InvalidDay);
        }

        var documentId = entry.Source == ReadingSource.Photo ? entry.DocumentId : null;
        if (documentId is { } photo && await documents.GetAsync(photo, who.AccountId, cancellationToken).ConfigureAwait(false) is null)
        {
            return Refused(entry, RecordOutcome.DocumentNotFound);
        }

        // A concurrent writer for the same day is rare (a photo and Home Assistant at once); one retry settles it.
        for (var attempt = 0; ; attempt++)
        {
            var result = await TryRecordAsync(target.Meter, entry with { DocumentId = documentId }, cancellationToken).ConfigureAwait(false);
            if (result is not null)
            {
                return result;
            }

            if (attempt > 0)
            {
                throw new InvalidOperationException("Two writers kept storing the same reading day.");
            }

            logger.ReadingRaced(target.Meter.Id);
        }
    }

    private async Task<RecordResult?> TryRecordAsync(Meter meter, ReadingEntry entry, CancellationToken cancellationToken)
    {
        var readings = await store.ListAsync(meter.Id, cancellationToken).ConfigureAwait(false);
        var same = readings.FirstOrDefault(reading => reading.Day == entry.Day);
        var others = readings.Where(reading => reading.Day != entry.Day).ToList();
        var finding = ReadingPlausibility.Assess(others, entry.Day, entry.Value, meter.Unit);
        var byPerson = entry.Source is ReadingSource.Manual or ReadingSource.Photo;
        if (!finding.IsPlausible && byPerson && !entry.ConfirmedUnusual)
        {
            logger.ReadingNeedsConfirmation(meter.Id, entry.Source, finding.Kind);
            return new RecordResult(RecordOutcome.NeedsConfirmation, same, finding);
        }

        var now = clock.GetUtcNow();
        RecordResult result;
        if (same is null)
        {
            var added = Reading.Record(meter.Id, entry.Day, entry.Value, entry.Source, entry.DocumentId, now);
            if (!finding.IsPlausible && !byPerson)
            {
                added.MarkForReview();
            }

            store.Add(added);
            result = new RecordResult(RecordOutcome.Added, added);
        }
        else
        {
            var decision = ReadingConflict.Decide(same, entry.Source, entry.Value, ReadingConflict.ToleranceFor(DailyUsageSeries.From(others), entry.Day, meter.Unit));
            if (decision.Replace)
            {
                same.Replace(entry.Value, entry.Source, entry.DocumentId, decision.Conflict, now);

                // The odd value of a source nobody confirms (Home Assistant) is marked as a new one is, also as a replacement.
                if (!finding.IsPlausible && !byPerson)
                {
                    same.MarkForReview();
                }

                result = new RecordResult(RecordOutcome.Replaced, same, Conflict: decision.Conflict);
            }
            else
            {
                // A checked bill's row is never marked: the next run of that bill would delete a marked one (JobQueue).
                if (decision.Conflict && same.Source != ReadingSource.Invoice)
                {
                    same.MarkForReview();
                }

                result = new RecordResult(RecordOutcome.Kept, same, Conflict: decision.Conflict);
            }
        }

        if (!await store.SaveAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        logger.ReadingRecorded(meter.Id, entry.Source, result.Outcome, result.Conflict);
        return result;
    }

    private RecordResult Refused(ReadingEntry entry, RecordOutcome outcome)
    {
        logger.ReadingRefused(entry.Source, outcome);
        return new RecordResult(outcome);
    }

    private static bool IsValidValue(decimal value) =>
        value >= 0m && value <= Reading.MaxValue && decimal.Round(value, Reading.MaxDecimalPlaces) == value;
}
