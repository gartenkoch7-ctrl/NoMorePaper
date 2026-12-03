namespace NoMorePaper.Domain.Supply.Analysis;

/// <summary>A rise from one price to the next (<see cref="PriceTrend.Increases"/>).</summary>
/// <param name="Before">The earlier price.</param>
/// <param name="After">The later, higher price.</param>
/// <param name="Change">Relative change, e.g. 0.12 for +12 %.</param>
public sealed record PriceStep(PricePoint Before, PricePoint After, decimal Change);
