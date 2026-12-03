using NoMorePaper.Domain.Documents;

namespace NoMorePaper.Domain.Supply.Analysis;

/// <summary>The result of <see cref="PrepaymentCheck.Assess"/>.</summary>
/// <param name="Deviation">(12 × prepayment − yearly cost) / yearly cost, e.g. 0.30 for 30 % too high.</param>
/// <param name="YearlyPrepayment">Twelve monthly prepayments.</param>
/// <param name="YearlyCost">The last bill's cost scaled to one year, rounded to cents.</param>
public sealed record PrepaymentAssessment(PrepaymentVerdict Verdict, decimal Deviation, Money YearlyPrepayment, Money YearlyCost);
