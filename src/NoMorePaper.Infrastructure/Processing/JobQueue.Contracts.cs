using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Application.Processing;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Infrastructure.Contracts;

namespace NoMorePaper.Infrastructure.Processing;

// The contract stage (M6, ADR-0029): after the deadlines (JobQueue.Deadlines.cs), only for texts with utility hints.
// The values it writes are in JobQueue.ContractValues.cs.
public sealed partial class JobQueue : IContractRecognitionQueue
{
    /// <inheritdoc />
    public async Task<ContractContext?> ReadContractContextAsync(JobClaim claim, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        var document = await ReadAsync(claim, cancellationToken).ConfigureAwait(false);
        if (document is null)
        {
            return null;
        }

        var correspondent = document.CorrespondentId is { } correspondentId
            ? await db.Correspondents.AsNoTracking().Where(entry => entry.Id == correspondentId).Select(entry => entry.Name)
                .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false)
            : null;
        var linked = await db.Set<ContractDocumentRow>().AsNoTracking().Where(link => link.DocumentId == document.Id)
            .Select(link => (Guid?)link.ContractId).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var blocked = await db.Set<ContractLinkBlockRow>().AsNoTracking().AnyAsync(block => block.DocumentId == document.Id, cancellationToken).ConfigureAwait(false);
        if (document.OwnerId is not { } owner)
        {
            return new ContractContext(correspondent, Guid.Empty, document.IsPrivate, linked, []);
        }

        // A private document's values only go to private contracts of its owner (ADR-0023), also when it is linked to
        // another contract: everyone who sees that contract would see them. A shared document keeps its linked contract.
        var contracts = document.IsPrivate
            ? db.Contracts.Where(contract => contract.OwnerId == owner && contract.IsPrivate)
            : db.Contracts.Where(contract => contract.Id == linked || contract.OwnerId == owner || !contract.IsPrivate);
        var found = await contracts.AsNoTracking().OrderBy(contract => contract.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        var ids = found.Select(contract => contract.Id).ToList();
        var meters = await db.Meters.AsNoTracking().Where(meter => ids.Contains(meter.ContractId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        var tariffs = await db.Tariffs.AsNoTracking().Where(tariff => ids.Contains(tariff.ContractId))
            .OrderBy(tariff => tariff.ValidFrom).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new ContractContext(correspondent, owner, document.IsPrivate, linked, [.. found.Select(contract =>
        {
            var meter = meters.SingleOrDefault(candidate => candidate.ContractId == contract.Id);
            return new ContractCandidate(
                contract.Id, contract.Commodity, contract.Provider, contract.ContractNumber, contract.State, meter?.Id, meter?.Unit, meter?.Number,
                [.. tariffs.Where(tariff => tariff.ContractId == contract.Id)]);
        })], blocked);
    }

    /// <inheritdoc />
    public async Task<ContractsCommit> CompleteContractsAsync(JobClaim claim, ContractPlan plan, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(plan);
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // The document first, then the job (see LockDocumentAsync). Linking a document by hand does not lock the
            // document: StillAsPlannedAsync locks the document's link row. A link added by hand after that check (or a
            // value of the same day another document's run wrote) ends in a unique key: the save throws, nothing is
            // taken, and the attempt fails like any other (FailAsync), so the next one plans again.
            await LockDocumentAsync(claim.DocumentId, cancellationToken).ConfigureAwait(false);
            var job = await LockClaimedJobAsync(claim, cancellationToken).ConfigureAwait(false);
            if (job is null)
            {
                return ContractsCommit.ClaimLost;
            }

            var document = await FindDocumentAsync(claim.DocumentId, cancellationToken).ConfigureAwait(false);
            if (!await StillAsPlannedAsync(document, plan, cancellationToken).ConfigureAwait(false))
            {
                // Planned for another owner, privacy or contract: nothing is taken, the next attempt plans again.
                job.Attempt--;
                job.ClaimId = null;
                job.LockedUntil = null;
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return ContractsCommit.Changed;
            }

            var freed = await Findings.RemoveUncheckedAsync(document.Id, cancellationToken).ConfigureAwait(false);
            var used = await WriteContractPlanAsync(document.Id, plan, cancellationToken).ConfigureAwait(false);
            await Findings.RemoveFreedCancellationsAsync(freed, used, cancellationToken).ConfigureAwait(false);
            db.ProcessingJobs.Remove(job);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return ContractsCommit.Done;
        }
    }

    // After the deadlines the contracts follow, for a text that names a commodity and a utility term (ContractHints);
    // every other job ends here. The check is the stage's own filter, so most documents never wait for the model twice.
    // A text that lost its hints (an edit, OCR again) loses what earlier runs read from it and nobody checked yet.
    // The caller holds the document's lock and saves.
    private async Task EndOrLookForContractsAsync(ProcessingJob job, Document document, CancellationToken cancellationToken)
    {
        if (document is { IsInTrash: false, OwnerId: not null, ContentText: { } text } && ContractHints.HasHints(text))
        {
            job.Stage = JobStage.Contracts;
            job.Attempt = 0;
            job.NextAttemptAt = time.GetUtcNow();
            job.ClaimId = null;
            job.LockedUntil = null;
            job.LastError = null;
            return;
        }

        if (!document.IsInTrash)
        {
            await Findings.ForgetAsync(document.Id, cancellationToken).ConfigureAwait(false);
        }

        db.ProcessingJobs.Remove(job);
    }

    // Owner, privacy and contract as when the plan was made, and the planned contract still there (a suggestion may
    // have been discarded meanwhile) and still one the document's values may go to (see ReadContractContextAsync).
    // The link row stays locked until the commit, so it is neither removed nor moved by hand meanwhile.
    private async Task<bool> StillAsPlannedAsync(Document document, ContractPlan plan, CancellationToken cancellationToken)
    {
        // Lock order of the stage, a discard and an unlink: document, contract, link. A discard locks the contract first and then deletes its links;
        // taking the link first here would wait for it while it waits for the contract of that very link.
        var current = await db.Database.SqlQuery<Guid>($"SELECT contract_id AS \"Value\" FROM contract_documents WHERE document_id = {document.Id}")
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var toLock = current.Concat([plan.LinkedContractId ?? Guid.Empty, plan.ContractId ?? Guid.Empty]).Where(id => id != Guid.Empty).Distinct().ToArray();
        if (toLock.Length > 0)
        {
            await db.Database.ExecuteSqlAsync($"SELECT id FROM contracts WHERE id = ANY({toLock}) ORDER BY id FOR KEY SHARE", cancellationToken).ConfigureAwait(false);
        }

        var links = await db.Database
            .SqlQuery<Guid>($"SELECT contract_id AS \"Value\" FROM contract_documents WHERE document_id = {document.Id} FOR UPDATE")
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var linked = links.Count == 0 ? (Guid?)null : links[0];
        var owner = document.OwnerId ?? Guid.Empty;
        if (owner != plan.OwnerId || document.IsPrivate != plan.IsPrivate || linked != plan.LinkedContractId)
        {
            return false;
        }

        if (plan.NewContract is not null || plan.ContractId is not { } contractId)
        {
            return true;
        }

        var target = db.Contracts.Where(contract => contract.Id == contractId);
        return document.IsPrivate
            ? await target.AnyAsync(contract => contract.OwnerId == owner && contract.IsPrivate, cancellationToken).ConfigureAwait(false)
            : await target.AnyAsync(cancellationToken).ConfigureAwait(false);
    }
}
