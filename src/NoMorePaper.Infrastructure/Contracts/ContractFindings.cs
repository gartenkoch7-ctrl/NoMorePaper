using Microsoft.EntityFrameworkCore;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Infrastructure.Persistence;

namespace NoMorePaper.Infrastructure.Contracts;

/// <summary>
/// What the contract stage read from a document and nobody checked yet: its unchecked tariffs, its bill values, its
/// shown price alerts and those alerts' automatic special cancellations. One place for the stage that replaces them on
/// a new run, and for the steps that take the document off its contract (unlink, discard, hand-over). The caller
/// holds the document's lock and saves; the deletes of values run at once, the deadlines are removed by the next save.
/// </summary>
internal sealed class ContractFindings(AppDbContext db)
{
    /// <summary>Deletes the document's unchecked values at once, before new rows are added, so the unique keys never see old and new together.</summary>
    /// <returns>The deadlines of the removed alerts: the caller decides about them (<see cref="RemoveFreedCancellationsAsync"/>).</returns>
    public async Task<List<Guid>> RemoveUncheckedAsync(Guid documentId, CancellationToken cancellationToken)
    {
        await db.Tariffs.Where(tariff => tariff.DocumentId == documentId && tariff.NeedsReview)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await db.Readings.Where(reading => reading.DocumentId == documentId && reading.Source == ReadingSource.Invoice && reading.NeedsReview)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        var alerts = db.Set<ContractPriceAlertRow>().Where(alert => alert.DocumentId == documentId && alert.DismissedAt == null);
        var freed = await alerts.Where(alert => alert.DeadlineId != null).Select(alert => alert.DeadlineId!.Value)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        await alerts.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        return freed;
    }

    /// <summary>
    /// The special cancellation of a removed alert goes with it, unless <paramref name="used"/> keeps it or a person
    /// confirmed or closed it.
    /// </summary>
    public async Task RemoveFreedCancellationsAsync(List<Guid> freed, Guid? used, CancellationToken cancellationToken)
    {
        if (freed.Count == 0)
        {
            return;
        }

        var deadlines = await db.Deadlines.Where(deadline => freed.Contains(deadline.Id) && deadline.Id != used)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        db.Deadlines.RemoveRange(deadlines.Where(deadline => deadline.IsAutomatic && deadline.State == DeadlineState.Open));
    }

    /// <summary>Removes everything unchecked the document brought, with its automatic cancellations.</summary>
    public async Task ForgetAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var freed = await RemoveUncheckedAsync(documentId, cancellationToken).ConfigureAwait(false);
        await RemoveFreedCancellationsAsync(freed, null, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// The automatic special cancellations of every price alert of a contract that is about to be deleted: the alert's
    /// foreign key only sets them free, so without this they stay open with nothing behind them.
    /// </summary>
    public async Task RemoveAlertCancellationsAsync(Guid contractId, CancellationToken cancellationToken)
    {
        var ids = await db.Set<ContractPriceAlertRow>().Where(alert => alert.ContractId == contractId && alert.DeadlineId != null)
            .Select(alert => alert.DeadlineId!.Value).ToListAsync(cancellationToken).ConfigureAwait(false);
        await RemoveFreedCancellationsAsync(ids, null, cancellationToken).ConfigureAwait(false);
    }
}
