using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Contracts.Contracts;

/// <summary>One row of the contracts list: the contract and the prices that apply today.</summary>
/// <param name="CurrentTariff">The prices valid today; <c>null</c> when none is known for today.</param>
public sealed record ContractSummaryDto(ContractDto Contract, TariffDto? CurrentTariff);
