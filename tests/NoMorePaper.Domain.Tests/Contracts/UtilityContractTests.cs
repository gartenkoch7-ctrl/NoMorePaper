using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Domain.Tests.Contracts;

public sealed class UtilityContractTests
{
    private static readonly DateTimeOffset s_at = new(2026, 12, 3, 9, 0, 0, TimeSpan.FromHours(1));
    private static readonly Guid s_owner = Guid.CreateVersion7();

    [Fact]
    public void Suggest_CountsOnlyOnceConfirmed()
    {
        var contract = UtilityContract.Suggest(s_owner, isPrivate: true, Commodity.Electricity, "  Stadtwerke ", " 4711 ", s_at);

        Assert.Equal((ContractState.Suggested, (DateTimeOffset?)null, "Stadtwerke", "4711"), (contract.State, contract.ConfirmedAt, contract.Provider, contract.ContractNumber));
        Assert.Equal((s_owner, true, Commodity.Electricity, 7), (contract.OwnerId, contract.IsPrivate, contract.Commodity, contract.Id.Version));

        contract.Confirm(s_at.AddHours(1));

        Assert.Equal((ContractState.Active, (DateTimeOffset?)s_at.AddHours(1), TimeSpan.Zero), (contract.State, contract.ConfirmedAt, contract.ChangedAt.Offset));
        Assert.Throws<InvalidOperationException>(() => contract.Confirm(s_at));
    }

    [Fact]
    public void Create_ByHand_CountsAtOnce()
    {
        var contract = UtilityContract.Create(s_owner, isPrivate: false, Commodity.Water, "Wasserwerk", null, s_at);

        Assert.Equal((ContractState.Active, (DateTimeOffset?)s_at, (string?)null), (contract.State, contract.ConfirmedAt, contract.ContractNumber));
    }

    [Fact]
    public void CreatingOrRenaming_RejectsWhatDoesNotFit()
    {
        Assert.Throws<ArgumentException>(() => UtilityContract.Create(Guid.Empty, false, Commodity.Gas, "Gas AG", null, s_at));
        Assert.Throws<ArgumentException>(() => UtilityContract.Create(s_owner, false, (Commodity)99, "Gas AG", null, s_at));
        Assert.Throws<ArgumentException>(() => UtilityContract.Create(s_owner, false, Commodity.Gas, "  ", null, s_at));
        Assert.Throws<ArgumentException>(() => UtilityContract.Create(s_owner, false, Commodity.Gas, null!, null, s_at));
        Assert.Throws<ArgumentException>(() => UtilityContract.Create(s_owner, false, Commodity.Gas, new string('x', UtilityContract.MaxProviderLength + 1), null, s_at));
        Assert.Throws<ArgumentException>(() => UtilityContract.Create(
            s_owner, false, Commodity.Gas, "Gas AG", new string('1', UtilityContract.MaxContractNumberLength + 1), s_at));
    }

    [Fact]
    public void Rename_SetPrivate_AndSetCosts_ChangeIt()
    {
        var contract = UtilityContract.Create(s_owner, false, Commodity.Gas, "Gas AG", "1", s_at);

        contract.Rename("Neue Gas AG", "  ", s_at.AddDays(1));
        contract.SetPrivate(true, s_at.AddDays(2));
        contract.SetCosts(new Money(84m, "EUR"), 0.12m, s_at.AddDays(3));

        Assert.Equal(("Neue Gas AG", (string?)null, true), (contract.Provider, contract.ContractNumber, contract.IsPrivate));
        Assert.Equal((new Money(84m, "EUR"), (decimal?)0.12m, s_at.AddDays(3)), (contract.MonthlyPrepayment, contract.TargetPrice, contract.ChangedAt));

        contract.SetCosts(null, null, s_at);
        Assert.Equal(((Money?)null, (decimal?)null), (contract.MonthlyPrepayment, contract.TargetPrice));
        Assert.Throws<ArgumentException>(() => contract.SetCosts(new Money(-1m, "EUR"), null, s_at));
        Assert.Throws<ArgumentException>(() => contract.SetCosts(null, -0.1m, s_at));
        Assert.Throws<ArgumentException>(() => contract.SetCosts(null, 0.1234567m, s_at));
    }

    [Fact]
    public void NextCancellation_NeedsAnActiveContract_WithTermAndNotice()
    {
        var today = new DateOnly(2026, 12, 3);
        var term = new ContractTerm(new DateOnly(2025, 4, 1), 24, 12);
        var notice = new NoticePeriod(6, NoticeUnit.Weeks);
        var contract = UtilityContract.Suggest(s_owner, false, Commodity.Electricity, "Stadtwerke", null, s_at);
        contract.SetTerm(term, notice, s_at);

        Assert.Null(contract.NextCancellationDate(today));

        contract.Confirm(s_at);
        Assert.Equal(new CancellationWindow(new DateOnly(2027, 2, 17), new DateOnly(2027, 3, 31)), contract.NextCancellation(today));
        Assert.Equal(new DateOnly(2027, 2, 17), contract.NextCancellationDate(today));

        contract.SetTerm(term, null, s_at);
        Assert.Null(contract.NextCancellation(today));
        contract.SetTerm(null, notice, s_at);
        Assert.Null(contract.NextCancellation(today));
        Assert.Equal(((ContractTerm?)null, notice), (contract.Term, contract.Notice));
    }

    [Fact]
    public void End_KeepsTheContract_WithoutFurtherCancellation()
    {
        var contract = UtilityContract.Create(s_owner, false, Commodity.DistrictHeating, "Fernwärme GmbH", null, s_at);
        contract.SetTerm(new ContractTerm(new DateOnly(2025, 1, 1), 12, 12), new NoticePeriod(1, NoticeUnit.Months), s_at);

        contract.End(new DateOnly(2026, 12, 31), s_at);

        Assert.Equal((ContractState.Ended, (DateOnly?)new DateOnly(2026, 12, 31)), (contract.State, contract.EndedOn));
        Assert.Null(contract.NextCancellation(new DateOnly(2026, 1, 1)));
        Assert.Throws<InvalidOperationException>(() => contract.End(new DateOnly(2027, 1, 1), s_at));
    }
}
