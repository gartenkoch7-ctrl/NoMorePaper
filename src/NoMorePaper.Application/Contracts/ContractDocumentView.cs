namespace NoMorePaper.Application.Contracts;

/// <summary>A document on a contract as one account sees it.</summary>
/// <param name="Suggested">Proposed by the recognition and not confirmed yet.</param>
public sealed record ContractDocumentView(Guid DocumentId, string Title, DateTimeOffset ReceivedAt, bool Suggested);
