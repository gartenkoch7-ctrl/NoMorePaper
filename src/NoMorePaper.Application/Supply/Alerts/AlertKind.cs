namespace NoMorePaper.Application.Supply.Alerts;

/// <summary>The notes the app gives about a contract (M6 track G). Stored nowhere: they are worked out from the contract each time.</summary>
public enum AlertKind
{
    /// <summary>A price increase was announced (read from <c>contract_price_alerts</c>, filled by the recognition).</summary>
    PriceIncrease,

    /// <summary>A day with far more consumption than the median of the 30 days before.</summary>
    HighUsage,

    /// <summary>The prepayment over a year is above the cost of the last bill by more than the threshold.</summary>
    PrepaymentTooHigh,

    /// <summary>The prepayment over a year is below the cost of the last bill by more than the threshold.</summary>
    PrepaymentTooLow,

    /// <summary>The meter should be read soon: the billing year ends within <see cref="ContractAlertRules.ReadingLeadDays"/> days.</summary>
    ReadingDue,
}
