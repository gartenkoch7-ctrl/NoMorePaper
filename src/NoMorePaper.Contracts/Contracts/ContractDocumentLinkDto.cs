namespace NoMorePaper.Contracts.Contracts;

/// <summary>Puts a document on a contract; a document belongs to at most one contract.</summary>
public sealed record ContractDocumentLinkDto(Guid DocumentId);
