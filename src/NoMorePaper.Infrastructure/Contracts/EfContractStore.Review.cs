using Microsoft.EntityFrameworkCore;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Infrastructure.Contracts;

// Taking a document off a contract, and the values a person checks or hides (M6 review).
public sealed partial class EfContractStore
{
    public async Task<bool> UnlinkDocumentAsync(Guid contractId, Guid documentId, CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var removed = await db.Set<ContractDocumentRow>().Where(link => link.ContractId == contractId && link.DocumentId == documentId)
                .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;
            if (!removed)
            {
                return false;
            }

            // Without the block the next run would suggest the same contract again, with the values read from it.
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO contract_link_blocks (document_id, blocked_at) VALUES ({documentId}, now()) ON CONFLICT (document_id) DO NOTHING",
                cancellationToken).ConfigureAwait(false);
            await new ContractFindings(db).ForgetAsync(documentId, cancellationToken).ConfigureAwait(false);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
    }

    public async Task<bool> ReleaseDocumentAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var unlinked = await db.Set<ContractDocumentRow>().Where(link => link.DocumentId == documentId)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;
        var unblocked = await db.Set<ContractLinkBlockRow>().Where(block => block.DocumentId == documentId)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;
        if (unlinked)
        {
            // The deadlines go with the next save of the caller.
            await new ContractFindings(db).ForgetAsync(documentId, cancellationToken).ConfigureAwait(false);
        }

        return unlinked || unblocked;
    }

    public Task<Tariff?> FindTariffAsync(Guid contractId, Guid tariffId, CancellationToken cancellationToken) =>
        db.Tariffs.SingleOrDefaultAsync(tariff => tariff.Id == tariffId && tariff.ContractId == contractId, cancellationToken);

    public Task<Reading?> FindReadingAsync(Guid contractId, Guid readingId, CancellationToken cancellationToken) =>
        db.Readings.SingleOrDefaultAsync(
            reading => reading.Id == readingId && db.Meters.Any(meter => meter.Id == reading.MeterId && meter.ContractId == contractId), cancellationToken);

    public async Task<bool> DismissPriceAlertAsync(Guid contractId, Guid alertId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var alert = await db.Set<ContractPriceAlertRow>()
            .SingleOrDefaultAsync(row => row.Id == alertId && row.ContractId == contractId, cancellationToken).ConfigureAwait(false);
        if (alert is null)
        {
            return false;
        }

        if (alert.DismissedAt is null)
        {
            alert.DismissedAt = at.ToUniversalTime();
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return true;
    }
}
