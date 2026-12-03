namespace NoMorePaper.Contracts.Supply;

/// <summary>
/// What an account wants to be told about its contracts (<c>GET|PUT /api/alert-settings</c>, Stitch 22h).
/// </summary>
/// <param name="PriceIncrease">Note on an announced price increase.</param>
/// <param name="HighUsage">Note on unusually high consumption.</param>
/// <param name="Prepayment">Note on a prepayment that does not fit.</param>
/// <param name="HighUsageFactor">A day counts as high above this multiple of the median of the 30 days before; above 1, at most 100, two decimal places.</param>
/// <param name="PrepaymentPercent">The prepayment does not fit when it deviates by more than this many percent; above 0, at most 500, whole percent.</param>
public sealed record AlertSettingsDto(bool PriceIncrease, bool HighUsage, bool Prepayment, decimal HighUsageFactor, decimal PrepaymentPercent);
