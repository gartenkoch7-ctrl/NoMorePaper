namespace NoMorePaper.Domain.Contracts;

/// <summary>Where a contract stands. Stored by name, so members may be added but never renamed.</summary>
public enum ContractState
{
    /// <summary>Proposed by the recognition (ADR-0014); counts only once somebody confirms it.</summary>
    Suggested,

    /// <summary>Running: created by hand or confirmed.</summary>
    Active,

    /// <summary>Over, e.g. after a cancellation; kept with its documents and history.</summary>
    Ended,
}
