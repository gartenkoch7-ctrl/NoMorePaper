using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts;

/// <summary>A contract with what its costs and its current price are worked out from.</summary>
/// <param name="Meter">Its meter; <c>null</c> while it has none.</param>
/// <param name="Tariffs">All its tariffs, by first day.</param>
/// <param name="Readings">All readings of its meter, by day.</param>
public sealed record ContractBundle(
    UtilityContract Contract, Meter? Meter, IReadOnlyList<Tariff> Tariffs, IReadOnlyList<Reading> Readings);
