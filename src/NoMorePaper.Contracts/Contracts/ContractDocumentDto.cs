namespace NoMorePaper.Contracts.Contracts;

/// <summary>A document hanging on a contract; a document belongs to at most one contract.</summary>
/// <param name="Title">The document's title.</param>
/// <param name="Suggested">Proposed by the recognition and not confirmed yet.</param>
public sealed record ContractDocumentDto(Guid DocumentId, string Title, DateTimeOffset ReceivedAt, bool Suggested);
