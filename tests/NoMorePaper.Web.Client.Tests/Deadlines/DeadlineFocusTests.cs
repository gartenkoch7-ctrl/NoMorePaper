using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Web.Client.Deadlines;
using Xunit;
using static NoMorePaper.Web.Client.Tests.Deadlines.DeadlineSamples;

namespace NoMorePaper.Web.Client.Tests.Deadlines;

public sealed class DeadlineFocusTests
{
    private static readonly DeadlineDto s_new = Deadline(Today.AddDays(3), automatic: true);
    private static readonly DeadlineDto s_week1 = Deadline(Today.AddDays(1));
    private static readonly DeadlineDto s_week2 = Deadline(Today.AddDays(2));
    private static readonly DeadlineDto s_done = Deadline(Today, state: DeadlineStateDto.Done);

    private static DeadlineGroups Groups(params DeadlineDto[] deadlines) => DeadlineGroups.From(deadlines, Today);

    [Fact]
    public void Locate_FindsGroupAndPlace_DoneOnlyWhenShown()
    {
        var groups = Groups(s_new, s_week1, s_week2, s_done);

        Assert.Equal((DeadlineGroup.Week, 1), DeadlineFocus.Locate(groups, showDone: false, s_week2.Id));
        Assert.Null(DeadlineFocus.Locate(groups, showDone: false, s_done.Id));
        Assert.Equal((DeadlineGroup.Done, 0), DeadlineFocus.Locate(groups, showDone: true, s_done.Id));
    }

    [Fact]
    public void AfterAction_GoesToTheEntryNowAtTheSamePlace()
    {
        // s_week1 was checked off: s_week2 moved up to its place.
        var after = Groups(s_new, s_week2, s_done);

        Assert.Equal(DeadlineFocus.Entry(s_week2.Id), DeadlineFocus.AfterAction(after, false, s_week1.Id, (DeadlineGroup.Week, 0), false, false));
    }

    [Fact]
    public void AfterAction_OfTheLastEntry_GoesToThePreviousOne()
    {
        var after = Groups(s_week1);

        Assert.Equal(DeadlineFocus.Entry(s_week1.Id), DeadlineFocus.AfterAction(after, false, s_week2.Id, (DeadlineGroup.Week, 1), false, false));
    }

    [Fact]
    public void AfterAction_StaysInTheFormerGroup_EvenWhenTheEntryMovedOn()
    {
        // The new one was confirmed and is in "Diese Woche" now; the group "Neu erkannt" is gone.
        var confirmed = s_new with { Automatic = false };
        var after = Groups(confirmed, s_week1);

        Assert.Equal(DeadlineFocus.Group(DeadlineGroup.Week), DeadlineFocus.AfterAction(after, false, s_new.Id, (DeadlineGroup.New, 0), false, false));
    }

    [Fact]
    public void AfterAction_WithFollow_GoesToTheEntryWhereverItIs()
    {
        var moved = s_new with { Automatic = false };
        var after = Groups(moved, s_week1);

        Assert.Equal(DeadlineFocus.Entry(s_new.Id), DeadlineFocus.AfterAction(after, false, s_new.Id, (DeadlineGroup.New, 0), true, false));
    }

    [Fact]
    public void AfterAction_WhenTheLastGroupEmptied_GoesToTheDoneSwitch_ThenToTheGroupBefore()
    {
        Assert.Equal(DeadlineFocus.DoneToggle, DeadlineFocus.AfterAction(Groups(s_week1, s_done), false, s_new.Id, (DeadlineGroup.Later, 0), false, false));
        Assert.Equal(DeadlineFocus.Group(DeadlineGroup.Week), DeadlineFocus.AfterAction(Groups(s_week1), false, s_new.Id, (DeadlineGroup.Later, 0), false, false));
    }

    [Fact]
    public void AfterAction_WhenNothingIsLeft_GoesToTheH1_AndAfterAFailedLoadToRetry()
    {
        Assert.Equal(DeadlineFocus.Heading, DeadlineFocus.AfterAction(Groups(), false, s_new.Id, (DeadlineGroup.Week, 0), false, false));
        Assert.Equal(DeadlineFocus.Heading, DeadlineFocus.AfterAction(Groups(), false, s_new.Id, null, false, false));
        Assert.Equal(DeadlineFocus.Retry, DeadlineFocus.AfterAction(Groups(s_week1), false, s_week1.Id, (DeadlineGroup.Week, 0), true, true));
    }

    [Fact]
    public void AfterAction_InTheDoneGroup_WhenItEmptied_GoesToTheGroupBefore()
    {
        var reopened = s_done with { State = DeadlineStateDto.Open };

        Assert.Equal(DeadlineFocus.Group(DeadlineGroup.Week), DeadlineFocus.AfterAction(Groups(reopened), true, s_done.Id, (DeadlineGroup.Done, 0), false, false));
    }

    [Fact]
    public void Ids_AreStable()
    {
        var id = Guid.Parse("0a1b2c3d-0000-0000-0000-000000000001");

        Assert.Equal("dl-h-0a1b2c3d000000000000000000000001", DeadlineFocus.Entry(id));
        Assert.Equal("dl-edit-0a1b2c3d000000000000000000000001", DeadlineFocus.Button(DeadlineFocus.EditAction, id));
        Assert.Equal("dl-group-overdue", DeadlineFocus.Group(DeadlineGroup.Overdue));
    }
}
