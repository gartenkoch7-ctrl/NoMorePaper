namespace NoMorePaper.Contracts.Supply;

/// <summary>
/// One note about a contract (<c>GET /api/contracts/{id}/alerts</c>). The figures depend on the kind: price increase: day it
/// applies from, new and old working price, change; high usage: the day, consumption, median, ratio; prepayment: yearly
/// prepayment, yearly cost of the last bill, deviation (0.31 is +31 %); reading due: the day only.
/// </summary>
/// <param name="Kind">What the note is about.</param>
/// <param name="Day">The day it refers to, if any.</param>
/// <param name="Value">The figure the note is about, if any.</param>
/// <param name="Reference">The figure it is compared with, if any.</param>
/// <param name="Ratio">The ratio or deviation, if any.</param>
/// <param name="Currency">The currency of money figures, otherwise <c>null</c>.</param>
public sealed record ContractAlertDto(
    ContractAlertKindDto Kind, DateOnly? Day, decimal? Value, decimal? Reference, decimal? Ratio, string? Currency);
