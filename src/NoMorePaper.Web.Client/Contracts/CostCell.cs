namespace NoMorePaper.Web.Client.Contracts;

/// <summary>A cell of the cost table: what one row (commodity or total) cost in one year.</summary>
/// <param name="Amounts">One amount per currency, by currency; empty when nothing was booked in that year.</param>
/// <param name="Estimated">At least one amount in it is estimated from a prepayment.</param>
public sealed record CostCell(IReadOnlyList<CostAmount> Amounts, bool Estimated);
