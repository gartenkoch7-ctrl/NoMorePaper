namespace NoMorePaper.Contracts.Contracts;

/// <summary>Ends an active contract.</summary>
/// <param name="LastDay">The last day of the contract; not before its start.</param>
public sealed record ContractEndDto(DateOnly LastDay);
