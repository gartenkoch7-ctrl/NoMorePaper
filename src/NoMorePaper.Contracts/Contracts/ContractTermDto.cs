namespace NoMorePaper.Contracts.Contracts;

/// <summary>Running time of a contract.</summary>
/// <param name="Start">First day of the contract.</param>
/// <param name="InitialMonths">First term in months, 0 to 120; 0 when there is none.</param>
/// <param name="RenewalMonths">Each renewal in months, 0 to 120; 0 when it runs on without fixed ends.</param>
public sealed record ContractTermDto(DateOnly Start, int InitialMonths, int RenewalMonths);
