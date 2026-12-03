using NoMorePaper.Application.Accounts;

namespace NoMorePaper.Application.Deadlines;

/// <summary>The deadlines of one document, for its viewer page.</summary>
public sealed class ListDocumentDeadlines(IDeadlineStore deadlines, ICurrentAccount current)
{
    /// <returns>The deadlines in any state, or <c>null</c> if the document does not exist or is private to another account.</returns>
    public Task<IReadOnlyList<DeadlineView>?> ListAsync(Guid documentId, CancellationToken cancellationToken) =>
        deadlines.ForDocumentAsync(documentId, current.Id, cancellationToken);
}
