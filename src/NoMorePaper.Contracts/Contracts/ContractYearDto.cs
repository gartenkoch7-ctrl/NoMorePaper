using NoMorePaper.Contracts.Classification;

namespace NoMorePaper.Contracts.Contracts;

/// <summary>Consumption and cost of one contract in one calendar year.</summary>
/// <param name="Consumption">In the meter's unit; <c>null</c> when the cost is estimated and no consumption is known.</param>
/// <param name="Cost">Gross, rounded to cents.</param>
/// <param name="Estimated">Taken from the monthly prepayment times twelve, not from prices and consumption.</param>
public sealed record ContractYearDto(int Year, decimal? Consumption, MoneyDto Cost, bool Estimated);
