using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Contracts.Contracts;

/// <summary>What all confirmed contracts of one commodity cost in one calendar year and currency (ADR-0014).</summary>
/// <param name="Cost">Gross, rounded to cents.</param>
/// <param name="Estimated">At least one contract in it is estimated from its monthly prepayment.</param>
public sealed record ContractCostDto(CommodityDto Commodity, int Year, MoneyDto Cost, bool Estimated);
