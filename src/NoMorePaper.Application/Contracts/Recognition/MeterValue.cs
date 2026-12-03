using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>A meter value with its day as printed on a bill (M6); never a consumption or a difference.</summary>
/// <param name="Day">The day the meter was read.</param>
/// <param name="Value">The meter value.</param>
/// <param name="Unit">The unit printed with it; <c>null</c> when none is printed.</param>
public sealed record MeterValue(DateOnly Day, decimal Value, Unit? Unit);
