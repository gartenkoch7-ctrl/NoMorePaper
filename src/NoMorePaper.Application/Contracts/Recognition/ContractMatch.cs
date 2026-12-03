namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>Where a utility document belongs (<see cref="ContractMatcher"/>).</summary>
/// <param name="Contract">The existing contract; <c>null</c> for a new suggestion or none.</param>
/// <param name="IsNew">A new contract is suggested ("neuer Vertrag").</param>
/// <param name="By">
/// How it was found, a fixed word safe to log: <c>linked</c>, <c>contract-number</c>, <c>meter-number</c>,
/// <c>provider</c>, <c>new</c>, <c>ambiguous</c>, <c>blocked</c> (taken off a contract or suggestion discarded) or <c>none</c>.
/// </param>
public sealed record ContractMatch(ContractCandidate? Contract, bool IsNew, string By)
{
    /// <summary>The document belongs to no contract; nothing is taken from it.</summary>
    public static ContractMatch None { get; } = new(null, false, "none");

    /// <summary>Whether values may be taken from the document.</summary>
    public bool Found => Contract is not null || IsNew;
}
