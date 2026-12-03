using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Documents;
using NoMorePaper.Domain.Supply.Readings;

namespace NoMorePaper.Application.Supply.Readings;

/// <summary>
/// A proposal for the value on a meter photo. The photo went through the normal intake and the local OCR (no cloud
/// service, ADR-0002); this reads the recognised text and picks a candidate (<see cref="MeterPhotoReader"/>) that
/// continues the meter's latest value. The result is only a proposal: the page reads it out and stores it after the
/// person confirmed it.
/// </summary>
public sealed class ProposeReadingFromPhoto(
    IReadingStore store, IDocumentTextReader documents, ICurrentAccount current, ILogger<ProposeReadingFromPhoto> logger)
{
    public async Task<PhotoProposal> ProposeAsync(Guid contractId, Guid documentId, CancellationToken cancellationToken)
    {
        var proposal = await BuildAsync(contractId, documentId, cancellationToken).ConfigureAwait(false);
        logger.PhotoProposed(contractId, proposal.Status);
        return proposal;
    }

    private async Task<PhotoProposal> BuildAsync(Guid contractId, Guid documentId, CancellationToken cancellationToken)
    {
        var scope = new ReaderScope(current.Id, IncludePrivate: true);
        if (await store.FindByContractAsync(contractId, scope, cancellationToken).ConfigureAwait(false) is not { } meter
            || await documents.GetAsync(documentId, current.Id, cancellationToken).ConfigureAwait(false) is not { } document)
        {
            return new PhotoProposal(PhotoProposalStatus.Unknown);
        }

        if (document.Text is null)
        {
            return new PhotoProposal(PhotoProposalStatus.Pending);
        }

        var readings = await store.ListAsync(meter.Meter.Id, cancellationToken).ConfigureAwait(false);
        var last = readings.OrderByDescending(reading => reading.Day).FirstOrDefault()?.Value;
        return MeterPhotoReader.Propose(document.Text, last) is { } value
            ? new PhotoProposal(PhotoProposalStatus.Found, value)
            : new PhotoProposal(PhotoProposalStatus.NotFound);
    }
}
