namespace NoMorePaper.Contracts.Contracts;

/// <summary>The contracts page: every contract the account sees (suggestions first) and the cost overview.</summary>
public sealed record ContractListDto(IReadOnlyList<ContractSummaryDto> Contracts, IReadOnlyList<ContractCostDto> Costs);
