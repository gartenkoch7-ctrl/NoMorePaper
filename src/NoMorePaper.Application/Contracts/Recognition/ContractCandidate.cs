using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>A contract the document may belong to (M6), with what the matcher compares and what the stage adds to.</summary>
/// <param name="Id">The contract.</param>
/// <param name="Commodity">What it supplies.</param>
/// <param name="Provider">The provider's name as kept.</param>
/// <param name="ContractNumber">Its contract or customer number, if known.</param>
/// <param name="State">Suggested, active or ended.</param>
/// <param name="MeterId">Its meter; <c>null</c> for a suggestion made by hand without one.</param>
/// <param name="MeterUnit">What the meter counts in.</param>
/// <param name="MeterNumber">The meter number, if known.</param>
/// <param name="Tariffs">Its tariffs, oldest first; the price increase compares with them.</param>
public sealed record ContractCandidate(
    Guid Id,
    Commodity Commodity,
    string Provider,
    string? ContractNumber,
    ContractState State,
    Guid? MeterId,
    Unit? MeterUnit,
    string? MeterNumber,
    IReadOnlyList<Tariff> Tariffs);
