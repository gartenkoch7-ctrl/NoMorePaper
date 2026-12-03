using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Domain.Contracts;
using NoMorePaper.Domain.Supply;
using Xunit;

namespace NoMorePaper.Application.Tests.Contracts.Recognition;

public sealed class ContractMatcherTests
{
    private static readonly ContractReading s_bill = ContractSamples.BillReading;

    [Fact]
    public void Match_TakesTheLinkedContract_WhateverTheText()
    {
        var linked = ContractSamples.Candidate(provider: "Ganz Anders", number: null);
        var context = ContractSamples.Context(ContractSamples.Candidate(), linked) with { LinkedContractId = linked.Id };

        Assert.Equal(new ContractMatch(linked, false, "linked"), ContractMatcher.Match(ContractReading.Nothing, context));
    }

    [Fact]
    public void Match_FindsNothing_ForALinkTheContextDoesNotHave()
    {
        var context = ContractSamples.Context(ContractSamples.Candidate()) with { LinkedContractId = Guid.CreateVersion7() };

        Assert.Equal(ContractMatch.None, ContractMatcher.Match(s_bill, context));
    }

    [Fact]
    public void Match_FindsNothing_ForABlockedDocument_ButStillTakesAContractItIsLinkedTo()
    {
        var candidate = ContractSamples.Candidate();
        var blocked = ContractSamples.Context(candidate) with { LinkBlocked = true };

        var match = ContractMatcher.Match(s_bill, blocked);
        Assert.Equal((false, "blocked"), (match.Found, match.By));
        Assert.Equal(new ContractMatch(candidate, false, "linked"), ContractMatcher.Match(s_bill, blocked with { LinkedContractId = candidate.Id }));
    }

    [Fact]
    public void Match_FindsNothing_ForADocumentOfNoUtility() =>
        Assert.Equal(ContractMatch.None, ContractMatcher.Match(s_bill with { Kind = ContractDocumentKind.Other }, ContractSamples.Context()));

    [Fact]
    public void Match_ByContractNumber_InAnySpelling_BeforeTheProvider()
    {
        var byNumber = ContractSamples.Candidate(provider: "Musterstadt Energie", number: "vn-4711-0815");
        var byProvider = ContractSamples.Candidate(number: null);

        var match = ContractMatcher.Match(s_bill, ContractSamples.Context(byProvider, byNumber));

        Assert.Equal(new ContractMatch(byNumber, false, "contract-number"), match);
    }

    [Fact]
    public void Match_ByMeterNumber_WhenTheContractNumberIsUnknown()
    {
        var byMeter = ContractSamples.Candidate(number: null, meterNumber: "1ESY1160012345");

        var match = ContractMatcher.Match(s_bill, ContractSamples.Context(ContractSamples.Candidate(number: "VN 1"), byMeter));

        Assert.Equal(new ContractMatch(byMeter, false, "meter-number"), match);
    }

    [Fact]
    public void Match_ByProvider_UnlessTheNumbersDiffer()
    {
        var withoutNumber = ContractSamples.Candidate(provider: "Stadtwerke Musterstadt GmbH", number: null);
        var otherNumber = ContractSamples.Candidate(number: "VN 1234 5678");

        Assert.Equal(new ContractMatch(withoutNumber, false, "provider"), ContractMatcher.Match(s_bill, ContractSamples.Context(withoutNumber)));
        Assert.Equal(new ContractMatch(null, true, "new"), ContractMatcher.Match(s_bill, ContractSamples.Context(otherNumber)));
    }

    [Fact]
    public void Match_OnlyAmongContractsOfTheSameCommodity()
    {
        var gas = ContractSamples.Candidate(commodity: Commodity.Gas);

        Assert.Equal(new ContractMatch(null, true, "new"), ContractMatcher.Match(s_bill, ContractSamples.Context(gas)));
    }

    [Fact]
    public void Match_SuggestsNothing_WithoutAProvider() =>
        Assert.Equal(ContractMatch.None, ContractMatcher.Match(s_bill with { Provider = null, ContractNumber = null, MeterNumber = null }, ContractSamples.Context()));

    [Fact]
    public void Match_PrefersARunningContract_OverASuggestionAndAnEndedOne()
    {
        var active = ContractSamples.Candidate(state: ContractState.Active);
        var suggested = ContractSamples.Candidate(state: ContractState.Suggested);
        var ended = ContractSamples.Candidate(state: ContractState.Ended);

        Assert.Equal(active, ContractMatcher.Match(s_bill, ContractSamples.Context(ended, suggested, active)).Contract);
        Assert.Equal(suggested, ContractMatcher.Match(s_bill, ContractSamples.Context(ended, suggested)).Contract);
    }

    [Fact]
    public void Match_IsAmbiguous_ForTwoEquallyGoodContracts()
    {
        var match = ContractMatcher.Match(s_bill, ContractSamples.Context(ContractSamples.Candidate(), ContractSamples.Candidate()));

        Assert.Equal(new ContractMatch(null, false, "ambiguous"), match);
        Assert.False(match.Found);
    }

    [Theory]
    [InlineData("Stadtwerke Musterstadt", "Stadtwerke Musterstadt GmbH", true)]
    [InlineData("Stadtwerke Beispielheim", "Stadtwerke Musterstadt", false)]
    [InlineData("Musterstadt", "Stadtwerke Musterstadt", true)]
    [InlineData("Energie Anderswo", "Stadtwerke Musterstadt", false)]
    public void SameProvider_NeedsTheLongerWordsOfOneInTheOther(string one, string other, bool same) =>
        Assert.Equal(same, ContractMatcher.SameProvider(one, other));

    [Fact]
    public void Match_PutsAWaterBillOnAWaterContract()
    {
        var water = ContractSamples.Candidate(commodity: Commodity.Water, number: "VN 4711 0815") with { MeterUnit = Unit.CubicMetre };

        Assert.Equal(water, ContractMatcher.Match(s_bill with { Commodity = Commodity.Water }, ContractSamples.Context(water)).Contract);
    }
}
