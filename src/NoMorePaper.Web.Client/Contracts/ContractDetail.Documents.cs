using NoMorePaper.Contracts.Documents;

namespace NoMorePaper.Web.Client.Contracts;

/// <summary>Documents on the contract: putting one on from the newest documents, taking one off.</summary>
public sealed partial class ContractDetail
{
    private const int CandidateCount = 50;

    private IReadOnlyList<DocumentSummaryDto> _candidates = [];
    private bool _linking;
    private string _picked = string.Empty;

    private async Task StartLinkAsync()
    {
        if (_busy)
        {
            return;
        }

        _error?.Clear();
        var result = await Documents.ListAsync(1, CandidateCount);
        if (!result.IsSuccess)
        {
            Logger.ContractActionFailed("candidates");
            if (_error is not null && result.Error is not null)
            {
                await _error.Announce(result.Error);
            }

            return;
        }

        var linked = _detail!.Documents.Select(document => document.DocumentId).ToHashSet();
        _candidates = [.. result.Value!.Where(document => !linked.Contains(document.Id))];
        _picked = string.Empty;
        _linking = true;
        _focus.On(ContractFocus.LinkPicker);
    }

    private void StopLink()
    {
        _linking = false;
        _focus.On(ContractFocus.LinkAction);
    }

    private async Task LinkAsync()
    {
        if (!Guid.TryParse(_picked, out var documentId))
        {
            // Said and focused, so choosing nothing is not a silent click.
            _focus.On(ContractFocus.LinkPicker);
            if (_error is not null)
            {
                await _error.Announce(L["CtLinkNoneChosen"].Value);
            }

            return;
        }

        var linked = await RunAsync(
            () => Api.LinkDocumentAsync(Id, documentId), "CtLinkedNote", ContractFocus.Document(documentId), Logger.ContractDocumentLinked, "link");
        _linking = !linked && _linking;
    }

    // After taking one off, focus goes to the next document's button, or to the heading when it was the last.
    private async Task UnlinkAsync(Guid documentId)
    {
        var documents = _detail!.Documents;
        var index = documents.ToList().FindIndex(document => document.DocumentId == documentId);
        var next = documents.Where(document => document.DocumentId != documentId).Select(document => document.DocumentId).ToList();
        var focus = next.Count == 0 ? ContractFocus.Documents : ContractFocus.Document(next[Math.Min(index, next.Count - 1)]);
        await RunAsync(
            () => Api.UnlinkDocumentAsync(Id, documentId), "CtUnlinkedNote", focus, Logger.ContractDocumentUnlinked, "unlink");
    }
}
