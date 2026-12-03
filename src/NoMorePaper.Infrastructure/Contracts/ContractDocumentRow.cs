namespace NoMorePaper.Infrastructure.Contracts;

/// <summary>
/// A row of <c>contract_documents</c>: a document hangs on a contract (ADR-0014). The document is the key, so it
/// belongs to at most one contract. Goes with the document and with the contract.
/// </summary>
internal sealed class ContractDocumentRow
{
    public Guid DocumentId { get; set; }

    public Guid ContractId { get; set; }

    /// <summary>Proposed by the recognition ("zu Vertrag X") and not confirmed yet.</summary>
    public bool Suggested { get; set; }

    public DateTimeOffset LinkedAt { get; set; }
}
