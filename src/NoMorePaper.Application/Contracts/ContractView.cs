using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts;

/// <summary>A contract as one account sees it, with what the list shows next to it.</summary>
/// <param name="Meter">Its meter; <c>null</c> while it has none.</param>
/// <param name="CanEdit">The account may change, confirm or end it: it is the owner (ADR-0023).</param>
/// <param name="CurrentTariff">The prices that apply today; <c>null</c> when none is known for today.</param>
/// <param name="NextCancellation">The next chance to cancel (<see cref="UtilityContract.NextCancellation"/>).</param>
public sealed record ContractView(
    UtilityContract Contract, Meter? Meter, bool CanEdit, Tariff? CurrentTariff, CancellationWindow? NextCancellation);
