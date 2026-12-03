using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Domain.Supply.Analysis;
using NoMorePaper.Infrastructure.Contracts;

namespace NoMorePaper.Infrastructure.Processing;

// What the contract stage writes (JobQueue.Contracts.cs); the caller holds the document's lock and saves.
public sealed partial class JobQueue
{
    // A new run of the same document replaces what the last one read and nobody checked or dismissed yet; a text without
    // utility hints keeps none of it. The rules are in ContractFindings, shared with unlinking and handing over.
    private ContractFindings Findings => new(db);

    // Returns the special cancellation the plan's price alert uses, if any.
    private async Task<Guid?> WriteContractPlanAsync(Guid documentId, ContractPlan plan, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        if (plan.NewContract is { } created)
        {
            db.Contracts.Add(created);
            if (plan.NewMeter is { } meter)
            {
                db.Meters.Add(meter);
            }
        }

        if (plan.ContractId is not { } contractId)
        {
            return null;
        }

        if (plan.SuggestLink)
        {
            db.Set<ContractDocumentRow>().Add(new ContractDocumentRow { DocumentId = documentId, ContractId = contractId, Suggested = true, LinkedAt = now });
        }

        // A tariff from the same day stays: it was checked or entered by hand, or another document brought it first.
        if (plan.Tariff is { } tariff
            && !await db.Tariffs.AnyAsync(other => other.ContractId == contractId && other.ValidFrom == tariff.ValidFrom, cancellationToken).ConfigureAwait(false))
        {
            db.Tariffs.Add(tariff);
        }

        if (plan.MeterId is { } meterId && plan.MeterUnit is { } unit)
        {
            await WriteMeterValuesAsync(documentId, meterId, unit, plan.MeterValues, now, cancellationToken).ConfigureAwait(false);
        }

        return plan.Increase is { } increase
            ? await WritePriceAlertAsync(documentId, contractId, increase, plan.SpecialCancellation, now, cancellationToken).ConfigureAwait(false)
            : null;
    }

    // One value per meter and day: a bill's value takes over a weaker source's when the two agree (ReadingConflict,
    // ADR-0029); when they differ much, the stored value stays and is marked, as does a stronger source's. A mark set
    // on a value that stays is not taken back by a later run: only the person clears it. Readings by hand and from Home
    // Assistant have no document, so no run deletes them; a bill's row that needs review is deleted by its next run.
    private async Task WriteMeterValuesAsync(
        Guid documentId, Guid meterId, Unit unit, IReadOnlyList<MeterValue> values, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (values.Count == 0)
        {
            return;
        }

        var days = values.Select(value => value.Day).Distinct().ToList();
        var existing = await db.Readings.Where(reading => reading.MeterId == meterId && days.Contains(reading.Day))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var tolerance = ReadingConflict.MinimumTolerance(unit);
        foreach (var value in values.DistinctBy(value => value.Day))
        {
            if (value.Value < 0m || value.Value > Reading.MaxValue || decimal.Round(value.Value, Reading.MaxDecimalPlaces) != value.Value)
            {
                continue;
            }

            var old = existing.Find(reading => reading.Day == value.Day);
            if (old is null)
            {
                db.Readings.Add(Reading.Record(meterId, value.Day, value.Value, ReadingSource.Invoice, documentId, now));
                continue;
            }

            // A bill's value of the same day (another bill's, or this bill's checked one) is never overwritten nor
            // marked: a mark would make another bill's checked value look unchecked, and a new run of that bill would
            // then delete it. The value read here is dropped.
            if (old.Source == ReadingSource.Invoice)
            {
                continue;
            }

            // A bill's row that still "needs review" is deleted by the next run of its document, so a weaker source's
            // value must never be turned into one (the old value would be lost). A bill that agrees with the stored value
            // confirms it (source stays): two sources agree. One that differs leaves the stored value in place, marked.
            var decision = ReadingConflict.Decide(old, ReadingSource.Invoice, value.Value, tolerance);
            if (decision.Replace && !decision.Conflict)
            {
                // Source and document stay: the row is not the bill's, so a later discard of the bill must not take it along.
                old.Confirm();
            }
            else if (decision.Conflict)
            {
                old.MarkForReview();
            }
        }
    }

    // There is no unique key on the alerts: one per contract and letter, and one per contract and day of the change,
    // also when it was dismissed (a dismissed hint does not come back with the next run or a copy of the letter). The
    // special cancellation is a deadline of the letter (M5), also when its hint was dismissed: the deadline stage of
    // this run leaves it alone, or took it over when it found it again (KeepAlertCancellationsAsync); either way it is
    // hooked on here when the plan still needs it. A copy of a letter brings no second deadline.
    private async Task<Guid?> WritePriceAlertAsync(
        Guid documentId, Guid contractId, PriceIncrease increase, Deadline? cancellation, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var alerts = db.Set<ContractPriceAlertRow>();
        var earlier = await alerts
            .Where(alert => alert.ContractId == contractId && (alert.DocumentId == documentId || alert.EffectiveFrom == increase.EffectiveFrom))
            .Select(alert => alert.DocumentId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (earlier.Exists(other => other != documentId))
        {
            return null;
        }

        var deadlineId = cancellation is null ? null : await KeepCancellationAsync(documentId, cancellation, cancellationToken).ConfigureAwait(false);
        if (earlier.Count > 0)
        {
            return deadlineId;
        }

        alerts.Add(new ContractPriceAlertRow
        {
            Id = Guid.CreateVersion7(now),
            ContractId = contractId,
            DocumentId = documentId,
            EffectiveFrom = increase.EffectiveFrom,
            OldWorkingPrice = increase.OldWorkingPrice,
            NewWorkingPrice = increase.NewWorkingPrice,
            OldBasePrice = increase.OldBasePrice,
            NewBasePrice = increase.NewBasePrice,
            BaseBasis = increase.BaseBasis?.ToString(),
            Currency = "EUR",
            DeadlineId = deadlineId,
            CreatedAt = now,
        });
        return deadlineId;
    }

    // The deadline stage may have found the same cancellation in the letter, or an editor changed it since
    // (Deadline.Matches): that one is kept, else the planned one is added.
    private async Task<Guid?> KeepCancellationAsync(Guid documentId, Deadline cancellation, CancellationToken cancellationToken)
    {
        var deadlines = await db.Deadlines.Where(deadline => deadline.DocumentId == documentId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var same = deadlines.Find(deadline => deadline.Matches(DeadlineKind.Cancellation, cancellation.DueDate));
        if (same is not null)
        {
            return same.Id;
        }

        db.Deadlines.Add(cancellation);
        return cancellation.Id;
    }
}
