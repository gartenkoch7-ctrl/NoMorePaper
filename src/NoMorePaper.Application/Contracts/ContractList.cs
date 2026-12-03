namespace NoMorePaper.Application.Contracts;

/// <summary>The contracts page: every contract the account sees and the cost overview over the confirmed ones.</summary>
public sealed record ContractList(IReadOnlyList<ContractView> Contracts, IReadOnlyList<CostLine> Costs);
