using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;

namespace NoMorePaper.Application.Contracts;

/// <summary>What an editor entered for a contract; the domain checks the values (<see cref="ArgumentException"/>).</summary>
public sealed record ContractEdit(
    Commodity Commodity,
    string Provider,
    string? ContractNumber,
    bool IsPrivate,
    ContractTerm? Term,
    NoticePeriod? Notice,
    Money? MonthlyPrepayment,
    decimal? TargetPrice)
{
    /// <summary>A new contract by hand; it counts at once.</summary>
    /// <exception cref="ArgumentException">A value is invalid.</exception>
    public UtilityContract CreateFor(Guid ownerId, DateTimeOffset at)
    {
        var contract = UtilityContract.Create(ownerId, IsPrivate, Commodity, Provider, ContractNumber, at);
        contract.SetTerm(Term, Notice, at);
        contract.SetCosts(MonthlyPrepayment, TargetPrice, at);
        return contract;
    }

    /// <summary>Sets every value on an existing contract.</summary>
    /// <exception cref="ArgumentException">A value is invalid, or the commodity differs: it never changes.</exception>
    public void ApplyTo(UtilityContract contract, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (contract.Commodity != Commodity)
        {
            throw new ArgumentException("The commodity of a contract does not change.", nameof(contract));
        }

        contract.Rename(Provider, ContractNumber, at);
        contract.SetTerm(Term, Notice, at);
        contract.SetCosts(MonthlyPrepayment, TargetPrice, at);
        contract.SetPrivate(IsPrivate, at);
    }

    /// <summary>The meter a new contract starts with: gas counts m³ as a gas meter does, the rest in the usual unit of the price.</summary>
    public static Unit MeterUnit(Commodity commodity) =>
        commodity == Commodity.Gas ? Unit.CubicMetre : CommodityUnits.PriceUnit(commodity);
}
