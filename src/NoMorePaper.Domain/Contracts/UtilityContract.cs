using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Domain.Contracts;

/// <summary>
/// A contract for electricity, gas, water or district heating (ADR-0014, ADR-0029) with one meter
/// (<see cref="Meter"/>) and its tariffs (<see cref="Tariff"/>). Documents hang on it (a document belongs to at most one
/// contract). The recognition only suggests a contract (<see cref="ContractState.Suggested"/>); it counts once somebody
/// confirms it. Like a document it has an owner and may be private (ADR-0023); edit rights are checked by the caller.
/// </summary>
public sealed class UtilityContract
{
    /// <summary>Longest provider name kept, e.g. "Stadtwerke Musterstadt".</summary>
    public const int MaxProviderLength = 100;

    /// <summary>Longest contract number kept.</summary>
    public const int MaxContractNumberLength = 64;

    // For EF Core; every other path goes through Suggest or Create.
    private UtilityContract()
    {
    }

    /// <summary>Version 7 GUID.</summary>
    public Guid Id { get; private set; }

    /// <summary>The account it belongs to.</summary>
    public Guid OwnerId { get; private set; }

    /// <summary>Only the owner sees it, as with a private document.</summary>
    public bool IsPrivate { get; private set; }

    /// <summary>What it supplies; fixed, as the meter's unit depends on it.</summary>
    public Commodity Commodity { get; private set; }

    public string Provider { get; private set; } = "";

    /// <summary>The provider's contract or customer number; <c>null</c> while not known.</summary>
    public string? ContractNumber { get; private set; }

    public ContractState State { get; private set; }

    /// <summary>Start and running time; <c>null</c> while not known.</summary>
    public ContractTerm? Term { get; private set; }

    /// <summary>Notice period; <c>null</c> while not known.</summary>
    public NoticePeriod? Notice { get; private set; }

    /// <summary>The monthly prepayment (Abschlag); <c>null</c> while not known.</summary>
    public Money? MonthlyPrepayment { get; private set; }

    /// <summary>The gross price per unit the user would like to pay (local comparison); <c>null</c> when none is set.</summary>
    public decimal? TargetPrice { get; private set; }

    /// <summary>The last day of the contract once it ended; <c>null</c> while it runs.</summary>
    public DateOnly? EndedOn { get; private set; }

    /// <summary>When it was confirmed or created by hand, in UTC; <c>null</c> while it is a suggestion.</summary>
    public DateTimeOffset? ConfirmedAt { get; private set; }

    /// <summary>Last change of any kind, in UTC.</summary>
    public DateTimeOffset ChangedAt { get; private set; }

    /// <summary>A contract proposed by the recognition; it counts once somebody confirms it.</summary>
    /// <exception cref="ArgumentException">A value is invalid.</exception>
    public static UtilityContract Suggest(Guid ownerId, bool isPrivate, Commodity commodity, string provider, string? contractNumber, DateTimeOffset at) =>
        Open(ownerId, isPrivate, commodity, provider, contractNumber, ContractState.Suggested, at);

    /// <summary>A contract added by hand; it counts at once.</summary>
    /// <exception cref="ArgumentException">A value is invalid.</exception>
    public static UtilityContract Create(Guid ownerId, bool isPrivate, Commodity commodity, string provider, string? contractNumber, DateTimeOffset at) =>
        Open(ownerId, isPrivate, commodity, provider, contractNumber, ContractState.Active, at);

    /// <summary>Confirms a suggested contract.</summary>
    /// <exception cref="InvalidOperationException">It is not a suggestion.</exception>
    public void Confirm(DateTimeOffset at)
    {
        RequireState(nameof(Confirm), ContractState.Suggested);
        State = ContractState.Active;
        ConfirmedAt = at.ToUniversalTime();
        Touch(at);
    }

    /// <summary>Sets provider and contract number as an editor chose them.</summary>
    /// <exception cref="ArgumentException">A value is invalid.</exception>
    public void Rename(string provider, string? contractNumber, DateTimeOffset at)
    {
        var name = provider?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > MaxProviderLength)
        {
            throw new ArgumentException($"A provider of 1 to {MaxProviderLength} characters.", nameof(provider));
        }

        var number = string.IsNullOrWhiteSpace(contractNumber) ? null : contractNumber.Trim();
        if (number is { Length: > MaxContractNumberLength })
        {
            throw new ArgumentException($"At most {MaxContractNumberLength} characters.", nameof(contractNumber));
        }

        Provider = name;
        ContractNumber = number;
        Touch(at);
    }

    /// <summary>Sets running time and notice period; either may be unknown (<c>null</c>).</summary>
    public void SetTerm(ContractTerm? term, NoticePeriod? notice, DateTimeOffset at)
    {
        Term = term;
        Notice = notice;
        Touch(at);
    }

    /// <summary>Sets the monthly prepayment and the target price per unit; either may be unknown (<c>null</c>).</summary>
    /// <exception cref="ArgumentException">The prepayment is negative, or the target price is negative or too precise.</exception>
    public void SetCosts(Money? monthlyPrepayment, decimal? targetPrice, DateTimeOffset at)
    {
        if (monthlyPrepayment is { Value: < 0m })
        {
            throw new ArgumentException("A prepayment is not negative.", nameof(monthlyPrepayment));
        }

        if (targetPrice is { } price)
        {
            // Same rules as a working price per unit.
            _ = new PriceComponent(price, PriceBasis.PerUnit);
        }

        MonthlyPrepayment = monthlyPrepayment;
        TargetPrice = targetPrice;
        Touch(at);
    }

    /// <summary>Makes it private (only the owner sees it) or shares it with the household.</summary>
    public void SetPrivate(bool isPrivate, DateTimeOffset at)
    {
        IsPrivate = isPrivate;
        Touch(at);
    }

    /// <summary>Ends the contract with <paramref name="lastDay"/>, e.g. after a cancellation; it is kept.</summary>
    /// <exception cref="InvalidOperationException">It is not active.</exception>
    public void End(DateOnly lastDay, DateTimeOffset at)
    {
        RequireState(nameof(End), ContractState.Active);
        State = ContractState.Ended;
        EndedOn = lastDay;
        Touch(at);
    }

    /// <summary>
    /// The next chance to cancel an active contract (ADR-0014): the last day a cancellation has to arrive and the end
    /// it leads to. The deadline "Kündigung" (M5) is due on <see cref="CancellationWindow.LastDay"/>.
    /// </summary>
    /// <returns>
    /// <c>null</c> when it is not active, running time or notice are unknown, or it has no fixed end any more
    /// (<see cref="ContractTerm.RenewalMonths"/> 0 after the first term).
    /// </returns>
    public CancellationWindow? NextCancellation(DateOnly today) =>
        State == ContractState.Active && Term is not null && Notice is not null ? Term.NextCancellation(Notice, today) : null;

    /// <summary>The last day the next cancellation has to arrive; see <see cref="NextCancellation"/>.</summary>
    public DateOnly? NextCancellationDate(DateOnly today) => NextCancellation(today)?.LastDay;

    private static UtilityContract Open(
        Guid ownerId, bool isPrivate, Commodity commodity, string provider, string? contractNumber, ContractState state, DateTimeOffset at)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("A contract belongs to an account.", nameof(ownerId));
        }

        if (!Enum.IsDefined(commodity))
        {
            throw new ArgumentException("Unknown commodity.", nameof(commodity));
        }

        var utc = at.ToUniversalTime();
        var contract = new UtilityContract
        {
            Id = Guid.CreateVersion7(utc),
            OwnerId = ownerId,
            IsPrivate = isPrivate,
            Commodity = commodity,
            State = state,
            ConfirmedAt = state == ContractState.Active ? utc : null,
        };
        contract.Rename(provider, contractNumber, at);
        return contract;
    }

    private void RequireState(string operation, ContractState allowed)
    {
        if (State != allowed)
        {
            throw new InvalidOperationException($"{operation} is not allowed for contract {Id} in state {State}.");
        }
    }

    private void Touch(DateTimeOffset at) => ChangedAt = at.ToUniversalTime();
}
