using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using Xunit;

namespace NoMorePaper.Domain.Tests.Deadlines;

public sealed class DeadlineTests
{
    private static readonly Guid s_document = Guid.CreateVersion7();
    private static readonly Guid s_actor = Guid.CreateVersion7();
    private static readonly DateTimeOffset s_at = new(2026, 12, 2, 10, 0, 0, TimeSpan.FromHours(1));
    private static readonly DateOnly s_due = new(2026, 12, 15);

    [Fact]
    public void Recognize_IsOpen_Automatic_AndKeepsItsValues()
    {
        var amount = new Money(84.20m, "EUR");

        var deadline = Deadline.Recognize(s_document, DeadlineKind.Payment, s_due, null, "  Rechnung bezahlen ", amount, s_at);

        Assert.NotEqual(Guid.Empty, deadline.Id);
        Assert.Equal((s_document, DeadlineKind.Payment, s_due, (TimeOnly?)null), (deadline.DocumentId, deadline.Kind, deadline.DueDate, deadline.DueTime));
        Assert.Equal(("Rechnung bezahlen", amount), (deadline.What, deadline.Amount));
        Assert.Equal((DeadlineState.Open, DeadlineSource.Recognized), (deadline.State, deadline.Source));
        Assert.True(deadline.IsAutomatic);
        Assert.Null(deadline.ConfirmedAt);
        Assert.Equal(s_at.ToUniversalTime(), deadline.ChangedAt);
        Assert.Equal(TimeSpan.Zero, deadline.ChangedAt.Offset);
    }

    [Fact]
    public void CreateManual_IsNotAutomatic_AndHasNoAmount()
    {
        var deadline = Deadline.CreateManual(s_document, DeadlineKind.Appointment, s_due, new TimeOnly(9, 30), "Arzt", s_at);

        Assert.Equal((DeadlineSource.Manual, false), (deadline.Source, deadline.IsAutomatic));
        Assert.Equal(new TimeOnly(9, 30), deadline.DueTime);
        Assert.Null(deadline.Amount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankDescription_IsNone(string? what) =>
        Assert.Null(Deadline.CreateManual(s_document, DeadlineKind.Other, s_due, null, what, s_at).What);

    [Fact]
    public void Create_RejectsAnEmptyDocument_ALongDescription_AnUnknownKind_AndATimeForOtherKinds()
    {
        Assert.Throws<ArgumentException>(() => Deadline.CreateManual(Guid.Empty, DeadlineKind.Other, s_due, null, null, s_at));
        Assert.Throws<ArgumentException>(() => Deadline.CreateManual(s_document, DeadlineKind.Other, s_due, null, new string('x', 81), s_at));
        Assert.Throws<ArgumentOutOfRangeException>(() => Deadline.CreateManual(s_document, (DeadlineKind)99, s_due, null, null, s_at));
        Assert.Throws<ArgumentException>(() => Deadline.Recognize(s_document, DeadlineKind.Payment, s_due, new TimeOnly(12, 0), null, null, s_at));
        Assert.Equal(80, Deadline.CreateManual(s_document, DeadlineKind.Other, s_due, null, new string('x', 80), s_at).What!.Length);
    }

    [Fact]
    public void Confirm_EndsAutomatic_AndKeepsTheFirstConfirmation()
    {
        var deadline = Recognized();
        var later = s_at.AddHours(1);

        deadline.Confirm(s_at);
        deadline.Confirm(later);

        Assert.False(deadline.IsAutomatic);
        Assert.Equal(s_at.ToUniversalTime(), deadline.ConfirmedAt);
        Assert.Equal(later.ToUniversalTime(), deadline.ChangedAt);
    }

    [Fact]
    public void Dismiss_ThenReopen()
    {
        var deadline = Recognized();

        deadline.Dismiss(s_at);
        Assert.Equal(DeadlineState.Dismissed, deadline.State);
        Assert.Throws<InvalidOperationException>(() => deadline.Confirm(s_at));
        Assert.Throws<InvalidOperationException>(() => deadline.Dismiss(s_at));

        deadline.Reopen(s_at);
        Assert.Equal(DeadlineState.Open, deadline.State);
    }

    [Fact]
    public void MarkDone_RecordsWhoAndWhen_AndReopenClearsIt()
    {
        var deadline = Recognized();

        deadline.MarkDone(s_actor, s_at);
        Assert.Equal((DeadlineState.Done, s_at.ToUniversalTime(), (Guid?)s_actor), (deadline.State, deadline.DoneAt, deadline.DoneBy));
        Assert.Throws<InvalidOperationException>(() => deadline.MarkDone(s_actor, s_at));

        deadline.Reopen(s_at);
        Assert.Equal((DeadlineState.Open, (DateTimeOffset?)null, (Guid?)null), (deadline.State, deadline.DoneAt, deadline.DoneBy));
        Assert.Throws<InvalidOperationException>(() => deadline.Reopen(s_at));
    }

    [Fact]
    public void MarkDone_NeedsSomebody() =>
        Assert.Throws<ArgumentException>(() => Recognized().MarkDone(Guid.Empty, s_at));

    [Fact]
    public void Change_SetsTheValues_AndConfirms()
    {
        var deadline = Recognized();
        var date = new DateOnly(2027, 1, 7);

        deadline.Change(DeadlineKind.Appointment, date, new TimeOnly(14, 0), "Termin beim Amt", s_at);

        Assert.Equal((DeadlineKind.Appointment, date, (TimeOnly?)new TimeOnly(14, 0), "Termin beim Amt"), (deadline.Kind, deadline.DueDate, deadline.DueTime, deadline.What));
        Assert.False(deadline.IsAutomatic);
        Assert.Equal(new Money(84.20m, "EUR"), deadline.Amount);
    }

    [Fact]
    public void Change_KeepsTheOriginalKindAndDay_FromTheFirstChangeOfThem()
    {
        var deadline = Recognized();
        var later = new DateOnly(2026, 12, 20);

        deadline.Change(DeadlineKind.Payment, later, null, "Rechnung", s_at);
        deadline.Change(DeadlineKind.Objection, later.AddDays(5), null, null, s_at);

        Assert.Equal((DeadlineKind.Payment, s_due), (deadline.OriginalKind, deadline.OriginalDue));
        Assert.True(deadline.Matches(DeadlineKind.Payment, s_due));
        Assert.True(deadline.Matches(DeadlineKind.Objection, later.AddDays(5)));
        Assert.False(deadline.Matches(DeadlineKind.Payment, later));
        Assert.False(deadline.Matches(DeadlineKind.Objection, s_due));
    }

    [Fact]
    public void Change_KeepsNothing_WhenKindAndDayStay_OrTheDeadlineWasAddedByHand()
    {
        var recognized = Recognized();
        var manual = Deadline.CreateManual(s_document, DeadlineKind.Payment, s_due, null, null, s_at);

        recognized.Change(DeadlineKind.Payment, s_due, null, "Anders beschrieben", s_at);
        manual.Change(DeadlineKind.Cancellation, s_due.AddDays(1), null, null, s_at);

        Assert.Equal(((DeadlineKind?)null, (DateOnly?)null), (recognized.OriginalKind, recognized.OriginalDue));
        Assert.Equal(((DeadlineKind?)null, (DateOnly?)null), (manual.OriginalKind, manual.OriginalDue));
        Assert.True(recognized.Matches(DeadlineKind.Payment, s_due));
        Assert.False(manual.Matches(DeadlineKind.Payment, s_due));
    }

    [Fact]
    public void Change_RejectsInvalidValues_AndChangesNothing()
    {
        var deadline = Recognized();

        Assert.Throws<ArgumentException>(() => deadline.Change(DeadlineKind.Payment, s_due, new TimeOnly(9, 0), null, s_at));

        Assert.True(deadline.IsAutomatic);
        Assert.Equal(DeadlineKind.Payment, deadline.Kind);
        Assert.Null(deadline.OriginalKind);
    }

    [Theory]
    [InlineData(DeadlineKind.Appointment, "2026-12-15", false)]
    [InlineData(DeadlineKind.Appointment, "2026-12-16", true)]
    [InlineData(DeadlineKind.Expiry, "2026-12-16", true)]
    [InlineData(DeadlineKind.Payment, "2027-03-01", false)]
    [InlineData(DeadlineKind.Cancellation, "2027-03-01", false)]
    public void IsPast_OnlyForAppointmentsAndExpiries_FromTheNextDay(DeadlineKind kind, string today, bool past) =>
        Assert.Equal(past, Deadline.CreateManual(s_document, kind, s_due, null, null, s_at).IsPast(DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData(DeadlineKind.Payment, "2026-12-15", false)]
    [InlineData(DeadlineKind.Payment, "2026-12-16", true)]
    [InlineData(DeadlineKind.Objection, "2027-01-16", true)]
    [InlineData(DeadlineKind.Appointment, "2026-12-16", false)]
    [InlineData(DeadlineKind.Expiry, "2027-12-16", false)]
    public void IsOverdue_ForOpenDeadlinesThatDoNotPassByThemselves(DeadlineKind kind, string today, bool overdue) =>
        Assert.Equal(overdue, Deadline.CreateManual(s_document, kind, s_due, null, null, s_at).IsOverdue(DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void IsOverdue_NotOnceDoneOrDismissed()
    {
        var done = Recognized();
        var dismissed = Recognized();
        done.MarkDone(s_actor, s_at);
        dismissed.Dismiss(s_at);
        var later = new DateOnly(2027, 2, 1);

        Assert.False(done.IsOverdue(later));
        Assert.False(dismissed.IsOverdue(later));
    }

    private static Deadline Recognized() =>
        Deadline.Recognize(s_document, DeadlineKind.Payment, s_due, null, "Rechnung", new Money(84.20m, "EUR"), s_at);
}
