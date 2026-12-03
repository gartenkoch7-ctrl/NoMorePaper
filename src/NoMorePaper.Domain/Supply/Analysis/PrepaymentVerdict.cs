namespace NoMorePaper.Domain.Supply.Analysis;

/// <summary>What <see cref="PrepaymentCheck"/> found.</summary>
public enum PrepaymentVerdict
{
    /// <summary>Twelve prepayments are within the threshold of the yearly cost.</summary>
    Fitting,

    /// <summary>Twelve prepayments are the threshold or more above the yearly cost: a credit is to be expected.</summary>
    TooHigh,

    /// <summary>Twelve prepayments are the threshold or more below the yearly cost: an additional payment is to be expected.</summary>
    TooLow,
}
