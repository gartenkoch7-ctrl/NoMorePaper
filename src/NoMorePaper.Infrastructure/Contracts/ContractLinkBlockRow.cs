namespace NoMorePaper.Infrastructure.Contracts;

/// <summary>
/// A row of <c>contract_link_blocks</c>: somebody took the document off a contract or threw the suggestion away, so the
/// recognition makes no contract suggestion for it again (M6 review). Put on a contract by hand, the block goes. Goes
/// with the document.
/// </summary>
internal sealed class ContractLinkBlockRow
{
    public Guid DocumentId { get; set; }

    public DateTimeOffset BlockedAt { get; set; }
}
