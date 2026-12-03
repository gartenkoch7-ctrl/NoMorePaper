using NoMorePaper.Application.Calendar;
using NoMorePaper.Domain.Deadlines;
using Xunit;

namespace NoMorePaper.Application.Tests.Calendar;

/// <summary>The sync of one account when the calendar answers (ADR-0028 "Abgleich").</summary>
public sealed class SyncCalendarTests
{
    private readonly CalendarHarness _h = new();

    [Fact]
    public async Task ANewDeadline_IsWrittenAsNew_WithTitleLinkAndLeadDays_AndRemembered()
    {
        var anna = _h.Connect();
        _h.Set(anna, DeadlineKind.Payment, DeadlineAdoption.AfterConfirmation, 5);
        var deadline = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(10), "Stadtwerke");

        Assert.Equal(CalendarSyncOutcome.Synced, await _h.RunAsync(anna));

        Assert.Equal(["report", $"put new {deadline.Id}"], _h.Take());
        var written = _h.Client.Written[deadline.Id];
        Assert.Equal(("Zahlung: Stadtwerke", CalendarHarness.LinkOf(deadline.DocumentId), 5), (written.Title, written.Link, written.LeadDays));
        Assert.Equal((deadline.DueDate, deadline.ChangedAt), (written.Date, written.Stamp));
        Assert.Equal(CalendarHarness.Credentials.AppPassword, _h.Client.LastCredentials?.AppPassword);
        var remembered = _h.Store.Events[(anna, deadline.Id)];
        Assert.Equal((FakeCalendarClient.AddressOf(deadline.Id), CalendarEventHash.Of(written)), (remembered.Href, remembered.ContentHash));
        var connection = _h.Connection(anna);
        Assert.Equal((CalendarSyncStatus.Ok, (string?)null), (connection.Status, connection.Problem));
        Assert.Equal((CalendarHarness.Start, CalendarHarness.Start), (connection.LastSyncAt, connection.LastFullSyncAt));
    }

    [Fact]
    public async Task AnUnchangedDeadline_IsNotWrittenAgain_AndVersionsAreComparedOnlyDaily()
    {
        var anna = _h.Connect();
        _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(10));
        await _h.RunAsync(anna);
        _h.Take();

        _h.Clock.Now += TimeSpan.FromMinutes(5);
        Assert.Equal(CalendarSyncOutcome.Synced, await _h.RunAsync(anna));
        Assert.Empty(_h.Take());

        _h.Clock.Now = CalendarHarness.Start + SyncCalendar.FullSyncInterval;
        await _h.RunAsync(anna);
        Assert.Equal(["report"], _h.Take());
        Assert.Equal(_h.Clock.Now, _h.Connection(anna).LastFullSyncAt);
    }

    [Fact]
    public async Task AChangedDeadline_IsWrittenOverItsVersion()
    {
        var anna = _h.Connect();
        var deadline = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(10));
        await _h.RunAsync(anna);
        _h.Take();

        _h.Clock.Now += TimeSpan.FromMinutes(5);
        deadline.Change(DeadlineKind.Payment, CalendarHarness.Today.AddDays(12), null, "Frist", _h.Clock.Now);
        await _h.RunAsync(anna);

        Assert.Equal([$"put match {deadline.Id}"], _h.Take());
        Assert.Equal(CalendarHarness.Today.AddDays(12), _h.Client.Written[deadline.Id].Date);
    }

    [Theory]
    [InlineData("done")]
    [InlineData("dismissed")]
    [InlineData("gone")]
    public async Task ADeadlineThatNoLongerBelongs_IsDeleted_AndForgotten(string change)
    {
        var anna = _h.Connect();
        var deadline = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(10));
        await _h.RunAsync(anna);
        _h.Take();

        switch (change)
        {
            case "done":
                deadline.MarkDone(anna, _h.Clock.Now);
                break;
            case "dismissed":
                deadline.Dismiss(_h.Clock.Now);
                break;
            default:
                _h.Hide(anna, deadline); // deleted, or its document went to the trash
                break;
        }

        await _h.RunAsync(anna);

        Assert.Equal([$"delete {deadline.Id}"], _h.Take());
        Assert.Empty(_h.Store.Events);
        Assert.Empty(_h.Client.Events);
    }

    [Fact]
    public async Task ADocumentTurnedPrivate_LeavesTheOtherAccountsCalendar_AndStaysInTheOwners()
    {
        var anna = _h.Connect();
        var bob = _h.Connect();
        var deadline = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(10));
        _h.See(bob, deadline);
        await _h.RunAsync(anna);
        await _h.RunAsync(bob);
        Assert.Equal(2, _h.Store.Events.Count);
        _h.Take();

        _h.Hide(bob, deadline);
        await _h.RunAsync(bob);
        await _h.RunAsync(anna);

        Assert.Equal([$"delete {deadline.Id}"], _h.Take());
        Assert.Equal([(anna, deadline.Id)], _h.Store.Events.Keys);
    }

    [Fact]
    public async Task TheKindsSetting_DecidesAboutRecognizedDeadlines()
    {
        var anna = _h.Connect();
        var recognized = _h.Recognized(anna, DeadlineKind.Cancellation, CalendarHarness.Today.AddDays(30));

        await _h.RunAsync(anna);
        Assert.Equal(["report"], _h.Take());

        _h.Set(anna, DeadlineKind.Cancellation, DeadlineAdoption.Automatic, 14);
        await _h.RunAsync(anna);
        Assert.Equal([$"put new {recognized.Id}"], _h.Take());

        _h.Set(anna, DeadlineKind.Cancellation, DeadlineAdoption.Never, 14);
        await _h.RunAsync(anna);
        Assert.Equal([$"delete {recognized.Id}"], _h.Take());
    }

    [Fact]
    public async Task APastAppointment_IsDeleted_AnOverduePaymentStays()
    {
        var anna = _h.Connect();
        var appointment = _h.Manual(anna, DeadlineKind.Appointment, CalendarHarness.Today, time: new TimeOnly(10, 30));
        _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today);
        await _h.RunAsync(anna);
        _h.Take();

        _h.Clock.Now += TimeSpan.FromDays(1);
        await _h.RunAsync(anna);

        Assert.Equal(["report", $"delete {appointment.Id}"], _h.Take());
        Assert.Single(_h.Store.Events);
    }

    [Fact]
    public async Task AnEventAlreadyThere_IsWrittenOver_After412()
    {
        var anna = _h.Connect();
        var deadline = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        _h.Client.Events[FakeCalendarClient.AddressOf(deadline.Id)] = "\"theirs\"";

        Assert.Equal(CalendarSyncOutcome.Synced, await _h.RunAsync(anna));

        Assert.Equal(["report", $"put new {deadline.Id}", $"put always {deadline.Id}"], _h.Take());
        Assert.Contains(5908, _h.Log.EventIds);
        Assert.NotEqual("\"theirs\"", _h.Store.Events[(anna, deadline.Id)].ETag);
    }

    [Fact]
    public async Task TheDailyComparison_WritesAgainWhatWasDeletedOrChangedInTheCalendar()
    {
        var anna = _h.Connect();
        var deleted = _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3));
        var changed = _h.Manual(anna, DeadlineKind.Objection, CalendarHarness.Today.AddDays(9));
        var kept = _h.Manual(anna, DeadlineKind.Submission, CalendarHarness.Today.AddDays(20));
        await _h.RunAsync(anna);
        _h.Take();

        _h.Client.Events.Remove(FakeCalendarClient.AddressOf(deleted.Id));
        _h.Client.Events[FakeCalendarClient.AddressOf(changed.Id)] = "\"edited-on-the-phone\"";
        _h.Clock.Now += SyncCalendar.FullSyncInterval;
        await _h.RunAsync(anna);

        var calls = _h.Take();
        Assert.Equal("report", calls[0]);
        Assert.Equal(new[] { $"put always {changed.Id}", $"put always {deleted.Id}" }.Order(), calls.Skip(1).Order());
        Assert.DoesNotContain(calls, call => call.Contains(kept.Id.ToString(), StringComparison.Ordinal));
        Assert.Contains(5911, _h.Log.EventIds);
    }

    [Fact]
    public async Task WithoutAConnection_NothingHappens()
    {
        Assert.Equal(CalendarSyncOutcome.NotConnected, await _h.RunAsync(Guid.CreateVersion7()));
        Assert.Empty(_h.Take());
    }

    [Fact]
    public async Task NothingOfTheCredentials_ReachesTheLog()
    {
        var anna = _h.Connect();
        _h.Manual(anna, DeadlineKind.Payment, CalendarHarness.Today.AddDays(3), "Stadtwerke");
        _h.Client.FailPut = CalendarProblem.Auth;

        await _h.RunAsync(anna);

        Assert.All(_h.Log.Messages, message =>
        {
            Assert.DoesNotContain(CalendarHarness.Credentials.AppleId, message, StringComparison.Ordinal);
            Assert.DoesNotContain(CalendarHarness.Credentials.AppPassword, message, StringComparison.Ordinal);
            Assert.DoesNotContain("Stadtwerke", message, StringComparison.Ordinal);
            Assert.DoesNotContain("icloud.com", message, StringComparison.Ordinal);
        });
    }
}
