using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts;

/// <summary>What all contracts of one commodity cost in one year and currency (ADR-0014).</summary>
/// <param name="Estimated">At least one contract in it is estimated from its prepayment (<c>ContractYearCost.Estimated</c>).</param>
public sealed record CostLine(Commodity Commodity, int Year, Money Cost, bool Estimated);
