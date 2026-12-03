using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Infrastructure.Contracts;

// Documents on a contract and the price alerts: the parts of the store that read the link tables.
public sealed partial class EfContractStore
{
    public async Task<IReadOnlyList<ContractDocumentView>> DocumentsAsync(Guid contractId, Guid viewerId, CancellationToken cancellationToken) =>
        await (from link in db.Set<ContractDocumentRow>().AsNoTracking()
               where link.ContractId == contractId
               join document in db.Documents.AsNoTracking() on link.DocumentId equals document.Id
               where document.OwnerId == viewerId || !document.IsPrivate
               orderby link.LinkedAt descending, document.Id
               select new ContractDocumentView(document.Id, document.Title, document.ReceivedAt, link.Suggested))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<PriceAlertView?> OpenPriceAlertAsync(Guid contractId, CancellationToken cancellationToken)
    {
        var row = await db.Set<ContractPriceAlertRow>().AsNoTracking()
            .Where(alert => alert.ContractId == contractId && alert.DismissedAt == null)
            .OrderByDescending(alert => alert.CreatedAt).ThenByDescending(alert => alert.Id)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return row is null ? null : new PriceAlertView(
            row.Id,
            row.ContractId,
            row.EffectiveFrom,
            row.OldWorkingPrice,
            row.NewWorkingPrice,
            row.OldBasePrice,
            row.NewBasePrice,
            Enum.TryParse<PriceBasis>(row.BaseBasis, out var basis) ? basis : null,
            row.Currency,
            row.DeadlineId,
            row.DocumentId);
    }

    public async Task<DocumentLinkResult> LinkDocumentAsync(
        Guid contractId, Guid documentId, Guid viewerId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var visible = await db.Documents.AsNoTracking()
            .AnyAsync(document => document.Id == documentId && (document.OwnerId == viewerId || !document.IsPrivate), cancellationToken)
            .ConfigureAwait(false);
        if (!visible)
        {
            return DocumentLinkResult.DocumentNotFound;
        }

        var links = db.Set<ContractDocumentRow>();
        var existing = await links.SingleOrDefaultAsync(link => link.DocumentId == documentId, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            if (existing.ContractId != contractId)
            {
                return await ElsewhereAsync(existing.ContractId, viewerId, cancellationToken).ConfigureAwait(false);
            }

            // Putting a proposed document on the contract confirms it.
            if (existing.Suggested)
            {
                existing.Suggested = false;
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            return DocumentLinkResult.AlreadyLinked;
        }

        // A person puts it on a contract: the recognition may match it again.
        var row = new ContractDocumentRow { DocumentId = documentId, ContractId = contractId, Suggested = false, LinkedAt = at.ToUniversalTime() };
        links.Add(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // Two requests put the same document somewhere at once: the key (the document) lets one win.
            db.Entry(row).State = EntityState.Detached;
            var winner = await links.AsNoTracking().Where(link => link.DocumentId == documentId).Select(link => (Guid?)link.ContractId)
                .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            return winner is { } other ? await ElsewhereAsync(other, viewerId, cancellationToken).ConfigureAwait(false) : DocumentLinkResult.LinkedElsewhere;
        }

        // Only after the link stuck: a lost race must not lift the block.
        await db.Set<ContractLinkBlockRow>().Where(block => block.DocumentId == documentId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        return DocumentLinkResult.Linked;
    }

    // The document is on another contract. One the viewer may not see is not told about (ADR-0023): the answer is the
    // one for a document that is not there.
    private async Task<DocumentLinkResult> ElsewhereAsync(Guid otherContractId, Guid viewerId, CancellationToken cancellationToken) =>
        await db.Contracts.AsNoTracking().AnyAsync(contract => contract.Id == otherContractId && (contract.OwnerId == viewerId || !contract.IsPrivate), cancellationToken)
            .ConfigureAwait(false)
            ? DocumentLinkResult.LinkedElsewhere
            : DocumentLinkResult.DocumentNotFound;

    public async Task ConfirmLinksAsync(Guid contractId, CancellationToken cancellationToken)
    {
        var proposed = await db.Set<ContractDocumentRow>().Where(link => link.ContractId == contractId && link.Suggested)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var link in proposed)
        {
            link.Suggested = false;
        }
    }
}
