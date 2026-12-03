using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Classification;

namespace NoMorePaper.Application.Contracts;

/// <summary>
/// The owner of a contract puts a document on it or takes one off (ADR-0014). A document belongs to at most one
/// contract (409 otherwise); one the account may not see is "not found". Taking a document off leaves the document,
/// and a deadline already made from it, as they are.
/// </summary>
public sealed class ChangeContractDocuments(IContractStore contracts, ICurrentAccount current, TimeProvider time, ILogger<ChangeContractDocuments> logger)
{
    public async Task<ChangeOutcome> LinkAsync(Guid contractId, Guid documentId, CancellationToken cancellationToken)
    {
        const string action = "link-document";
        var (contract, outcome) = await ContractGuard.LoadAsync(contracts, current, logger, contractId, action, cancellationToken).ConfigureAwait(false);
        if (contract is null)
        {
            return outcome;
        }

        var result = await contracts.LinkDocumentAsync(contractId, documentId, current.Id, time.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        switch (result)
        {
            case DocumentLinkResult.DocumentNotFound:
                return Refused(ChangeOutcome.NotFound, action, contractId);
            case DocumentLinkResult.LinkedElsewhere:
                return Refused(ChangeOutcome.Conflict, action, contractId);
            case DocumentLinkResult.Linked:
                logger.ContractDocumentLinked(contractId, documentId, current.Id);
                return ChangeOutcome.Changed;
            default:
                return ChangeOutcome.Changed;
        }
    }

    public async Task<ChangeOutcome> UnlinkAsync(Guid contractId, Guid documentId, CancellationToken cancellationToken)
    {
        const string action = "unlink-document";
        var (contract, outcome) = await ContractGuard.LoadAsync(contracts, current, logger, contractId, action, cancellationToken).ConfigureAwait(false);
        if (contract is null)
        {
            return outcome;
        }

        if (!await contracts.UnlinkDocumentAsync(contractId, documentId, cancellationToken).ConfigureAwait(false))
        {
            return Refused(ChangeOutcome.NotFound, action, contractId);
        }

        logger.ContractDocumentUnlinked(contractId, documentId, current.Id);
        return ChangeOutcome.Changed;
    }

    private ChangeOutcome Refused(ChangeOutcome outcome, string action, Guid contractId)
    {
        logger.ContractChangeRefused(current.Id, outcome, action, contractId);
        return outcome;
    }
}
