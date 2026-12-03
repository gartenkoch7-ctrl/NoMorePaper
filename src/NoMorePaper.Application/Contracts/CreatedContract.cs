using NoMorePaper.Application.Classification;

namespace NoMorePaper.Application.Contracts;

/// <summary>The result of <see cref="CreateContract"/>.</summary>
/// <param name="ContractId">The new contract when <paramref name="Outcome"/> is <see cref="ChangeOutcome.Changed"/>, else <c>null</c>.</param>
public sealed record CreatedContract(ChangeOutcome Outcome, Guid? ContractId);
