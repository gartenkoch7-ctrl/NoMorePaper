namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>
/// What the contract stage reads besides the document (M6): its correspondent for the prompt, the owner and privacy
/// the plan is made for, the contract it hangs on already and the contracts it may be matched to. A private document
/// is matched only to private contracts of its owner, so nothing read from it shows on a shared contract (ADR-0023);
/// a shared one to the owner's contracts and to the shared contracts of the household.
/// </summary>
/// <param name="Correspondent">Name of the document's correspondent; <c>null</c> when it has none.</param>
/// <param name="OwnerId">The document's owner.</param>
/// <param name="IsPrivate">Whether the document is private.</param>
/// <param name="LinkedContractId">The contract the document hangs on, suggested or confirmed; <c>null</c> when none.</param>
/// <param name="Candidates">
/// The contracts its values may go to (a private document's only to private contracts of its owner), with the linked
/// one when it is among them.
/// </param>
/// <param name="LinkBlocked">Somebody took the document off a contract or threw its suggestion away: no new suggestion for it (it matches only a contract it is put on by hand).</param>
public sealed record ContractContext(
    string? Correspondent,
    Guid OwnerId,
    bool IsPrivate,
    Guid? LinkedContractId,
    IReadOnlyList<ContractCandidate> Candidates,
    bool LinkBlocked = false);
