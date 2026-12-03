using NoMorePaper.Web.Client.Contracts;
using Xunit;

namespace NoMorePaper.Web.Client.Tests.Contracts;

public sealed class ContractFocusTests
{
    private static readonly Guid s_a = Guid.CreateVersion7();
    private static readonly Guid s_b = Guid.CreateVersion7();
    private static readonly Guid s_c = Guid.CreateVersion7();

    [Fact]
    public void AfterConfirming_FocusGoesToMyContracts() =>
        Assert.Equal(ContractFocus.Mine, ContractFocus.AfterSuggestion([s_b], 0, confirmed: true, loadFailed: false));

    [Fact]
    public void AfterDiscarding_FocusGoesToTheNextSuggestion_OrThePreviousOneAtTheEnd()
    {
        Assert.Equal(ContractFocus.Card(s_b), ContractFocus.AfterSuggestion([s_b, s_c], 0, confirmed: false, loadFailed: false));
        Assert.Equal(ContractFocus.Card(s_a), ContractFocus.AfterSuggestion([s_a], 1, confirmed: false, loadFailed: false));
        Assert.Equal(ContractFocus.Mine, ContractFocus.AfterSuggestion([], 0, confirmed: false, loadFailed: false));
    }

    [Fact]
    public void WhenTheReloadFailed_FocusGoesToRetry() =>
        Assert.Equal(ContractFocus.Retry, ContractFocus.AfterSuggestion([s_a], 0, confirmed: true, loadFailed: true));

    [Fact]
    public void ElementIds_AreStableAndDistinct()
    {
        Assert.Equal($"ct-card-{s_a:N}", ContractFocus.Card(s_a));
        Assert.NotEqual(ContractFocus.Card(s_a), ContractFocus.Document(s_a));
    }

    [Fact]
    public void Links_PointToTheFixedRoutesOfTheOtherTracks()
    {
        Assert.Equal($"vertraege/{s_a}/messung", ContractLinks.Reading(s_a));
        Assert.Equal($"vertraege/{s_a}/kuendigung", ContractLinks.Cancellation(s_a));
        Assert.Equal($"vertraege/{s_a}/verlauf", ContractLinks.History(s_a));
        Assert.Equal($"vertraege/{s_a}", ContractLinks.Of(s_a));
    }
}
