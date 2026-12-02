using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Web.Client.Deadlines;
using Xunit;
using static NoMorePaper.Web.Client.Tests.Deadlines.DeadlineSamples;

namespace NoMorePaper.Web.Client.Tests.Deadlines;

public sealed class DeadlineGroupsTests
{
    [Theory]
    [InlineData(2026, 12, 14, 2026, 12, 20)]
    [InlineData(2026, 12, 19, 2026, 12, 20)]
    [InlineData(2026, 12, 20, 2026, 12, 20)]
    [InlineData(2026, 12, 21, 2026, 12, 27)]
    public void EndOfWeek_IsTheComingSunday_OrTodayOnASunday(int y, int m, int d, int ey, int em, int ed) =>
        Assert.Equal(new DateOnly(ey, em, ed), DeadlineGroups.EndOfWeek(new DateOnly(y, m, d)));

    [Fact]
    public void GroupOf_AutomaticOpenDeadline_IsNew_EvenWhenOverdue()
    {
        Assert.Equal(DeadlineGroup.New, DeadlineGroups.GroupOf(Deadline(Today.AddDays(30), automatic: true), Today));
        Assert.Equal(DeadlineGroup.New, DeadlineGroups.GroupOf(Deadline(Today.AddDays(-3), automatic: true), Today));
    }

    [Fact]
    public void OverdueCount_IncludesNewlyRecognizedOverdueOnes()
    {
        var groups = DeadlineGroups.From(
            [Deadline(Today.AddDays(-3), automatic: true), Deadline(Today.AddDays(2), automatic: true), Deadline(Today.AddDays(-1))],
            Today);

        Assert.Single(groups.Overdue);
        Assert.Equal(2, groups.OverdueCount(Today));
    }

    [Fact]
    public void GroupOf_OpenDeadlineBeforeToday_IsOverdue()
    {
        Assert.Equal(DeadlineGroup.Overdue, DeadlineGroups.GroupOf(Deadline(Today.AddDays(-1)), Today));
        Assert.Equal(DeadlineGroup.Week, DeadlineGroups.GroupOf(Deadline(Today), Today));
    }

    [Theory]
    [InlineData(DeadlineKindDto.Appointment)]
    [InlineData(DeadlineKindDto.Expiry)]
    public void GroupOf_AppointmentOrExpiryGoneBy_IsNeverOverdue(DeadlineKindDto kind)
    {
        var past = Deadline(Today.AddDays(-2), kind);

        Assert.True(DeadlineGroups.IsPast(past, Today));
        Assert.False(DeadlineGroups.IsOverdue(past, Today));
        Assert.Equal(0, DeadlineGroups.OverdueDays(past, Today));
        Assert.Equal(DeadlineGroup.Week, DeadlineGroups.GroupOf(past, Today));
    }

    [Fact]
    public void GroupOf_ServerFlagPast_IsNeverOverdue_WhateverTheKind()
    {
        var past = Deadline(Today.AddDays(-2), DeadlineKindDto.Other, past: true);

        Assert.False(DeadlineGroups.IsOverdue(past, Today));
    }

    [Fact]
    public void GroupOf_UntilSunday_IsThisWeek_AfterIsLater()
    {
        Assert.Equal(DeadlineGroup.Week, DeadlineGroups.GroupOf(Deadline(new DateOnly(2026, 12, 20)), Today));
        Assert.Equal(DeadlineGroup.Later, DeadlineGroups.GroupOf(Deadline(new DateOnly(2026, 12, 21)), Today));
    }

    [Fact]
    public void GroupOf_DoneDeadline_IsDone_EvenWhenAutomaticOrOverdue()
    {
        Assert.Equal(DeadlineGroup.Done, DeadlineGroups.GroupOf(Deadline(Today.AddDays(-5), state: DeadlineStateDto.Done, automatic: true), Today));
        Assert.False(DeadlineGroups.IsOverdue(Deadline(Today.AddDays(-5), state: DeadlineStateDto.Done), Today));
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(-3, 3)]
    [InlineData(0, 0)]
    [InlineData(2, 0)]
    public void OverdueDays_CountsFromTheDueDate(int offset, int expected) =>
        Assert.Equal(expected, DeadlineGroups.OverdueDays(Deadline(Today.AddDays(offset)), Today));

    [Fact]
    public void From_SortsIntoGroups_ByDateAndTime_AndLeavesOutDismissed()
    {
        var later = Deadline(Today.AddDays(40));
        var weekLate = Deadline(Today.AddDays(2), DeadlineKindDto.Appointment, time: new TimeOnly(15, 0));
        var weekEarly = Deadline(Today.AddDays(2), DeadlineKindDto.Appointment, time: new TimeOnly(9, 30));
        var weekAllDay = Deadline(Today.AddDays(2));
        var overdue = Deadline(Today.AddDays(-3));
        var recognized = Deadline(Today.AddDays(1), automatic: true);
        var done = Deadline(Today.AddDays(-10), state: DeadlineStateDto.Done);
        var dismissed = Deadline(Today, state: DeadlineStateDto.Dismissed);

        var groups = DeadlineGroups.From([later, weekLate, dismissed, weekEarly, done, overdue, recognized, weekAllDay], Today);

        Assert.Equal([recognized], groups.New);
        Assert.Equal([overdue], groups.Overdue);
        Assert.Equal([weekAllDay, weekEarly, weekLate], groups.Week);
        Assert.Equal([later], groups.Later);
        Assert.Equal([done], groups.Done);
        Assert.Same(groups.Week, groups[DeadlineGroup.Week]);
        Assert.Equal(4, groups.OpenCount(Today));
        Assert.True(groups.HasOpen);
    }

    [Fact]
    public void OpenCount_LeavesOutPastAppointmentsAndExpiries()
    {
        var past = Deadline(Today.AddDays(-30), DeadlineKindDto.Appointment);
        var expired = Deadline(Today.AddDays(-2), DeadlineKindDto.Expiry);
        var current = Deadline(Today.AddDays(1));

        var groups = DeadlineGroups.From([past, expired, current], Today);

        Assert.Equal(1, groups.OpenCount(Today));
    }

    [Fact]
    public void From_OnlyDone_HasNoOpen()
    {
        var groups = DeadlineGroups.From([Deadline(Today, state: DeadlineStateDto.Done)], Today);

        Assert.False(groups.HasOpen);
        Assert.Equal(0, groups.OpenCount(Today));
        Assert.False(DeadlineGroups.Empty.HasOpen);
    }

    [Fact]
    public void OpenGroups_AreInPageOrder() =>
        Assert.Equal([DeadlineGroup.New, DeadlineGroup.Overdue, DeadlineGroup.Week, DeadlineGroup.Later], DeadlineGroups.OpenGroups);
}
