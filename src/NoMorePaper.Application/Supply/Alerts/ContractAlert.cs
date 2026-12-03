namespace NoMorePaper.Application.Supply.Alerts;

/// <summary>
/// One note about a contract. The meaning of the figures depends on the kind: <see cref="AlertKind.PriceIncrease"/>: day it
/// applies from, new and old working price; <see cref="AlertKind.HighUsage"/>: the day, its consumption, the median, the
/// ratio; prepayment: yearly prepayment, yearly cost of the last bill, deviation (0.31 is +31 %); <see cref="AlertKind.ReadingDue"/>:
/// the reading day only.
/// </summary>
/// <param name="Kind">What the note is about.</param>
/// <param name="Day">The day it refers to, if any.</param>
/// <param name="Value">The figure the note is about (see above), if any.</param>
/// <param name="Reference">The figure it is compared with, if any.</param>
/// <param name="Ratio">The ratio or deviation, if any.</param>
/// <param name="Currency">The currency of money figures, otherwise <c>null</c>.</param>
public sealed record ContractAlert(AlertKind Kind, DateOnly? Day, decimal? Value, decimal? Reference, decimal? Ratio, string? Currency);
