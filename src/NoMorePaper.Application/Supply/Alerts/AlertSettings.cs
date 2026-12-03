using NoMorePaper.Domain.Supply.Analysis;

namespace NoMorePaper.Application.Supply.Alerts;

/// <summary>
/// What an account wants to be told about its contracts (Stitch 22h, M6 track G). The reading reminder has no switch: it is
/// a date, not a judgement. <see cref="PrepaymentThreshold"/> is a fraction (0.25 is 25 %).
/// </summary>
public sealed record AlertSettings(
    bool PriceIncrease, bool HighUsage, bool Prepayment, decimal HighUsageFactor, decimal PrepaymentThreshold)
{
    /// <summary>The factory setting: everything on, 3 × the median, 25 % (ADR-0029).</summary>
    public static AlertSettings Default { get; } = new(true, true, true, HighUsageDetector.DefaultFactor, PrepaymentCheck.DefaultThreshold);

    /// <summary>Whether both thresholds are within what the domain rules accept (factor above 1 up to 100; threshold above 0 up to 500 %), with two decimal places at most.</summary>
    public bool IsValid =>
        HighUsageFactor is > 1m and <= HighUsageDetector.MaxFactor
        && PrepaymentThreshold is > 0m and <= PrepaymentCheck.MaxThreshold
        && decimal.Round(HighUsageFactor, 2) == HighUsageFactor
        && decimal.Round(PrepaymentThreshold, 2) == PrepaymentThreshold;
}
