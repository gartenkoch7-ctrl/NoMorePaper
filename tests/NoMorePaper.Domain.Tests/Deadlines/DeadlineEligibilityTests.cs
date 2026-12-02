using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using Xunit;

namespace NoMorePaper.Domain.Tests.Deadlines;

/// <summary>The rule for calendar and reminders: privacy, trash, every adoption, past and done deadlines.</summary>
public sealed class DeadlineEligibilityTests
{
    private static readonly Guid s_owner = Guid.CreateVersion7();
    private static readonly Guid s_other = Guid.CreateVersion7();
    private static readonly DateTimeOffset s_at = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly s_today = new(2026, 12, 2);
    private static readonly DateOnly s_due = new(2026, 12, 15);

    [Fact]
    public void AConfirmedDeadline_OfASharedDocument_BelongsToEveryAccount_RemindedLeadDaysAhead()
    {
        var document = Shared();
        var deadline = Confirmed(document, DeadlineKind.Payment);
        var setting = DeadlineDefaults.For(DeadlineKind.Payment);

        Assert.Equal(new DateOnly(2026, 12, 12), DeadlineEligibility.For(deadline, document, s_owner, setting, s_today));
        Assert.Equal(new DateOnly(2026, 12, 12), DeadlineEligibility.For(deadline, document, s_other, setting, s_today));
    }

    [Fact]
    public void APrivateDocument_OnlyForItsOwner()
    {
        var document = Document.Receive("Brief", s_at, s_owner, isPrivate: true);
        var deadline = Confirmed(document, DeadlineKind.Payment);
        var setting = DeadlineDefaults.For(DeadlineKind.Payment);

        Assert.NotNull(DeadlineEligibility.For(deadline, document, s_owner, setting, s_today));
        Assert.Null(DeadlineEligibility.For(deadline, document, s_other, setting, s_today));
    }

    [Fact]
    public void ADocumentInTheTrash_ForNobody()
    {
        var document = Shared();
        var deadline = Confirmed(document, DeadlineKind.Payment);
        document.MoveToTrash(s_owner, s_at);

        Assert.Null(DeadlineEligibility.For(deadline, document, s_owner, DeadlineDefaults.For(DeadlineKind.Payment), s_today));
    }

    [Theory]
    [InlineData(DeadlineAdoption.Automatic, true, true)]
    [InlineData(DeadlineAdoption.Automatic, false, true)]
    [InlineData(DeadlineAdoption.AfterConfirmation, true, true)]
    [InlineData(DeadlineAdoption.AfterConfirmation, false, false)]
    [InlineData(DeadlineAdoption.Never, true, false)]
    [InlineData(DeadlineAdoption.Never, false, false)]
    public void TheAdoption_Decides(DeadlineAdoption adoption, bool confirmed, bool belongs)
    {
        var document = Shared();
        var deadline = Recognized(document, DeadlineKind.Cancellation);
        if (confirmed)
        {
            deadline.Confirm(s_at);
        }

        var remindOn = DeadlineEligibility.For(deadline, document, s_owner, new DeadlineKindSetting(DeadlineKind.Cancellation, adoption, 14), s_today);

        Assert.Equal(belongs ? new DateOnly(2026, 12, 1) : null, remindOn);
    }

    [Fact]
    public void AManualDeadline_CountsAsConfirmed()
    {
        var document = Shared();
        var deadline = Deadline.CreateManual(document.Id, DeadlineKind.Submission, s_due, null, null, s_at);

        Assert.NotNull(DeadlineEligibility.For(deadline, document, s_owner, DeadlineDefaults.For(DeadlineKind.Submission), s_today));
    }

    [Fact]
    public void DoneOrDismissed_BelongsNowhere()
    {
        var document = Shared();
        var done = Confirmed(document, DeadlineKind.Payment);
        var dismissed = Recognized(document, DeadlineKind.Payment);
        done.MarkDone(s_owner, s_at);
        dismissed.Dismiss(s_at);
        var setting = new DeadlineKindSetting(DeadlineKind.Payment, DeadlineAdoption.Automatic, 3);

        Assert.Null(DeadlineEligibility.For(done, document, s_owner, setting, s_today));
        Assert.Null(DeadlineEligibility.For(dismissed, document, s_owner, setting, s_today));
    }

    [Fact]
    public void APastAppointment_GoesAway_AnOverduePaymentStays()
    {
        var document = Shared();
        var appointment = Confirmed(document, DeadlineKind.Appointment);
        var payment = Confirmed(document, DeadlineKind.Payment);
        var dayAfter = s_due.AddDays(1);

        Assert.NotNull(DeadlineEligibility.For(appointment, document, s_owner, DeadlineDefaults.For(DeadlineKind.Appointment), s_due));
        Assert.Null(DeadlineEligibility.For(appointment, document, s_owner, DeadlineDefaults.For(DeadlineKind.Appointment), dayAfter));
        Assert.NotNull(DeadlineEligibility.For(payment, document, s_owner, DeadlineDefaults.For(DeadlineKind.Payment), dayAfter));
    }

    [Fact]
    public void WithVisibilityKnown_TheDocumentIsNotNeeded()
    {
        var deadline = Confirmed(Shared(), DeadlineKind.Expiry);
        var setting = DeadlineDefaults.For(DeadlineKind.Expiry);

        Assert.Equal(new DateOnly(2026, 11, 15), DeadlineEligibility.For(deadline, documentVisible: true, setting, s_today));
        Assert.Null(DeadlineEligibility.For(deadline, documentVisible: false, setting, s_today));
    }

    [Fact]
    public void RemindOn_WithoutLeadTime_IsTheDueDate() =>
        Assert.Equal(s_due, DeadlineEligibility.RemindOn(Confirmed(Shared(), DeadlineKind.Other), new DeadlineKindSetting(DeadlineKind.Other, DeadlineAdoption.Automatic, 0)));

    [Fact]
    public void MismatchedArguments_AreRejected()
    {
        var document = Shared();
        var deadline = Confirmed(document, DeadlineKind.Payment);

        Assert.Throws<ArgumentException>(() => DeadlineEligibility.For(deadline, Shared(), s_owner, DeadlineDefaults.For(DeadlineKind.Payment), s_today));
        Assert.Throws<ArgumentException>(() => DeadlineEligibility.For(deadline, document, s_owner, DeadlineDefaults.For(DeadlineKind.Expiry), s_today));
        Assert.Throws<ArgumentException>(() => DeadlineEligibility.RemindOn(deadline, DeadlineDefaults.For(DeadlineKind.Expiry)));
    }

    private static Document Shared() => Document.Receive("Rechnung", s_at, s_owner, isPrivate: false);

    private static Deadline Recognized(Document document, DeadlineKind kind) =>
        Deadline.Recognize(document.Id, kind, s_due, null, null, null, s_at);

    private static Deadline Confirmed(Document document, DeadlineKind kind)
    {
        var deadline = Recognized(document, kind);
        deadline.Confirm(s_at);
        return deadline;
    }
}
