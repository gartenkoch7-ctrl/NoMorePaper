using NoMorePaper.Domain.Documents;

namespace NoMorePaper.Domain.Supply.Analysis;

/// <summary>
/// Whether the monthly prepayment (Abschlag) fits (ADR-0029, hints): twelve prepayments against the cost of the last
/// bill scaled to a year. A hint is due from the threshold on (setting, factory default ±25 %). The deviation is
/// compared after rounding to 0.01 %, so the scaling's decimal noise never decides; a threshold above 100 % can
/// only find "too high", because a prepayment of 0 is −100 %.
/// </summary>
public static class PrepaymentCheck
{
    /// <summary>Factory default of the threshold: 25 %.</summary>
    public const decimal DefaultThreshold = 0.25m;

    /// <summary>Largest threshold accepted: 500 %.</summary>
    public const decimal MaxThreshold = 5m;

    private const int MonthsPerYear = 12;

    /// <param name="monthlyPrepayment">The current monthly prepayment.</param>
    /// <param name="lastBillCost">The gross cost on the last bill (consumption and base price, before prepayments).</param>
    /// <param name="lastBillPeriod">The period of the last bill; its cost is scaled to a year day by day (<see cref="BillingPeriod.YearFraction"/>).</param>
    /// <param name="threshold">From this relative deviation on a hint is due; above 0, at most <see cref="MaxThreshold"/>.</param>
    /// <returns><c>null</c> when the bill cost nothing (or was a credit): there is nothing to compare with.</returns>
    /// <exception cref="ArgumentException">The currencies differ, the prepayment is negative, or the threshold is out of range.</exception>
    public static PrepaymentAssessment? Assess(Money monthlyPrepayment, Money lastBillCost, BillingPeriod lastBillPeriod, decimal threshold = DefaultThreshold)
    {
        ArgumentNullException.ThrowIfNull(monthlyPrepayment);
        ArgumentNullException.ThrowIfNull(lastBillCost);
        ArgumentNullException.ThrowIfNull(lastBillPeriod);
        if (threshold is <= 0m or > MaxThreshold)
        {
            throw new ArgumentException($"Above 0, at most {MaxThreshold}.", nameof(threshold));
        }

        if (monthlyPrepayment.Currency != lastBillCost.Currency)
        {
            throw new ArgumentException("Prepayment and bill have different currencies.", nameof(lastBillCost));
        }

        if (monthlyPrepayment.Value < 0m)
        {
            throw new ArgumentException("A prepayment is not negative.", nameof(monthlyPrepayment));
        }

        if (lastBillCost.Value <= 0m)
        {
            return null;
        }

        var yearlyCost = lastBillCost.Value / lastBillPeriod.YearFraction();
        var yearlyPrepayment = monthlyPrepayment.Value * MonthsPerYear;
        var deviation = decimal.Round((yearlyPrepayment - yearlyCost) / yearlyCost, PriceTrend.ChangeDecimalPlaces, MidpointRounding.AwayFromZero);
        var verdict = deviation >= threshold ? PrepaymentVerdict.TooHigh
            : deviation <= -threshold ? PrepaymentVerdict.TooLow
            : PrepaymentVerdict.Fitting;
        var currency = lastBillCost.Currency;
        return new PrepaymentAssessment(
            verdict,
            deviation,
            new Money(yearlyPrepayment, currency),
            new Money(decimal.Round(yearlyCost, TariffPrices.CostDecimalPlaces, MidpointRounding.AwayFromZero), currency));
    }
}
