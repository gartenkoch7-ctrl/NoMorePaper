using Microsoft.EntityFrameworkCore;
using NoMorePaper.Domain.Contracts;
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
            // The document first, as the stage does: both delete the same unchecked values and deadlines.
            await db.Database.ExecuteSqlAsync($"SELECT 1 FROM documents WHERE id = {documentId} FOR NO KEY UPDATE", cancellationToken).ConfigureAwait(false);
            // Then the contract, before its link is deleted: the order of a discard and of the stage.
            await db.Database.ExecuteSqlAsync($"SELECT 1 FROM contracts WHERE id = {contractId} FOR NO KEY UPDATE", cancellationToken).ConfigureAwait(false);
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

    public async Task<bool> ReleaseDocumentAsync(Guid documentId, bool documentIsShared, CancellationToken cancellationToken)
    {
        // A shared document on a shared contract stays visible to everybody who sees the contract: nothing to release.
        if (documentIsShared && await db.Set<ContractDocumentRow>().AnyAsync(
            link => link.DocumentId == documentId && db.Contracts.Any(contract => contract.Id == link.ContractId && !contract.IsPrivate), cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        // Lock order of the stage, a discard and an unlink: document (the caller), contract, link (a hand link only holds the
        // contract's foreign key share). Only the contracts locked here are touched, a link added meanwhile stays.
        var contractIds = await db.Database.SqlQuery<Guid>(
            $"SELECT id AS \"Value\" FROM contracts WHERE id IN (SELECT contract_id FROM contract_documents WHERE document_id = {documentId}) ORDER BY id FOR UPDATE")
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        await db.Set<ContractDocumentRow>().Where(link => link.DocumentId == documentId && contractIds.Contains(link.ContractId))
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        var unblocked = await db.Set<ContractLinkBlockRow>().Where(block => block.DocumentId == documentId)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;
        if (contractIds.Count == 0)
        {
            return unblocked;
        }

        // The deadlines go with the next save of the caller. Checked values stay on the contract but no longer name a
        // document the contract's owner may not see; a suggestion only this document made is dropped with its meter, unless a checked or hand-entered value hangs on it.
        await new ContractFindings(db).ForgetAsync(documentId, cancellationToken).ConfigureAwait(false);
        await db.Tariffs.Where(tariff => tariff.DocumentId == documentId).ExecuteUpdateAsync(set => set.SetProperty(tariff => tariff.DocumentId, (Guid?)null), cancellationToken).ConfigureAwait(false);
        await db.Readings.Where(reading => reading.DocumentId == documentId).ExecuteUpdateAsync(set => set.SetProperty(reading => reading.DocumentId, (Guid?)null), cancellationToken).ConfigureAwait(false);
        await db.Set<ContractPriceAlertRow>().Where(alert => alert.DocumentId == documentId).ExecuteUpdateAsync(set => set.SetProperty(alert => alert.DocumentId, (Guid?)null), cancellationToken).ConfigureAwait(false);
        var orphans = db.Contracts.Where(contract => contractIds.Contains(contract.Id) && contract.State == ContractState.Suggested
            && !db.Set<ContractDocumentRow>().Any(link => link.ContractId == contract.Id)
            && !db.Tariffs.Any(tariff => tariff.ContractId == contract.Id)
            && !db.Readings.Any(reading => db.Meters.Any(meter => meter.Id == reading.MeterId && meter.ContractId == contract.Id)));
        foreach (var id in await orphans.Select(contract => contract.Id).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            await new ContractFindings(db).RemoveAlertCancellationsAsync(id, cancellationToken).ConfigureAwait(false);
        }

        await orphans.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        return true;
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
            return await TrySaveAsync(cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    public async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        // A discard needs the transaction and the locks of SaveAsync; this path would skip them.
        if (_discarding.Count > 0)
        {
            throw new InvalidOperationException("A pending discard must be written with SaveAsync.");
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            // A new run of the document replaced the row meanwhile: what the person checked is gone, not a server error.
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
