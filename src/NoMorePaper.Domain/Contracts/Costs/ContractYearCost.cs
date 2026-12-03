using NoMorePaper.Domain.Documents;

namespace NoMorePaper.Domain.Contracts.Costs;

/// <summary>What a contract cost in one calendar year (ADR-0014), see <see cref="YearCostCalculator"/>.</summary>
/// <param name="Year">The calendar year.</param>
/// <param name="Cost">The gross cost for the days of the year the contract ran, in cents.</param>
/// <param name="Estimated">
/// Taken from the monthly prepayment times twelve, because consumption or prices do not cover every day of the year;
/// <c>false</c> when it is the tariff prices times the consumption read from the meter.
/// </param>
/// <param name="Consumption">The consumption of the year in the meter's unit; <c>null</c> when the cost is estimated.</param>
public sealed record ContractYearCost(int Year, Money Cost, bool Estimated, decimal? Consumption);
