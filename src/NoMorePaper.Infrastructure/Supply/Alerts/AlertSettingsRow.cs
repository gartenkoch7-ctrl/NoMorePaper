namespace NoMorePaper.Infrastructure.Supply.Alerts;

/// <summary>A row of <c>alert_settings</c>: what an account wants to be told about its contracts (M6 track G). An account without a row has the default.</summary>
internal sealed class AlertSettingsRow
{
    public Guid AccountId { get; set; }

    public bool PriceIncrease { get; set; }

    public bool HighUsage { get; set; }

    public bool Prepayment { get; set; }

    public decimal HighUsageFactor { get; set; }

    public decimal PrepaymentThreshold { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
