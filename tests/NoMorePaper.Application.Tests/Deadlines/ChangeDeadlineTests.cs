using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Application.Tests.Classification;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using Xunit;

namespace NoMorePaper.Application.Tests.Deadlines;

/// <summary>Changing a deadline: who may, which steps fit which state, what an edit does.</summary>
public sealed class ChangeDeadlineTests
{
    private static readonly DateOnly s_due = new(2026, 12, 15);
    private static readonly DateTimeOffset s_now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeDocumentFieldsStore _documents = new();
    private readonly FakeDeadlineStore _deadlines;
    private readonly FakeCurrentAccount _current = new();
    private readonly RecordingLogger<ChangeDeadline> _log = new();
    private readonly ChangeDeadline _change;

    public ChangeDeadlineTests()
    {
        _deadlines = new FakeDeadlineStore(_documents);
        _change = new ChangeDeadline(_deadlines, _documents, _current, new FixedClock(s_now), _log);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheOwner_ConfirmsARecognizedDeadline_AndItStopsBeingAutomatic()
    {
        var deadline = AddDeadline(_documents.Add(_current.Id, isPrivate: true));
        Assert.True(deadline.IsAutomatic);

        Assert.Equal(ChangeOutcome.Changed, await _change.ConfirmAsync(deadline.Id, Ct));

        Assert.False(deadline.IsAutomatic);
        Assert.Equal(1, _documents.Saves);
        Assert.Equal([5830], _log.EventIds);
    }

    [Fact]
    public async Task EveryStep_FollowsTheStateMachine()
    {
        var deadline = AddDeadline(_documents.Add(_current.Id, isPrivate: false));

        Assert.Equal(ChangeOutcome.Changed, await _change.MarkDoneAsync(deadline.Id, Ct));
        Assert.Equal((DeadlineState.Done, _current.Id), (deadline.State, deadline.DoneBy));
        Assert.Equal(ChangeOutcome.Changed, await _change.ReopenAsync(deadline.Id, Ct));
        Assert.Equal(DeadlineState.Open, deadline.State);
        Assert.Equal(ChangeOutcome.Changed, await _change.DismissAsync(deadline.Id, Ct));
        Assert.Equal(DeadlineState.Dismissed, deadline.State);
        Assert.Equal(ChangeOutcome.Changed, await _change.ReopenAsync(deadline.Id, Ct));
        Assert.Equal([5832, 5833, 5831, 5833], _log.EventIds);
    }

    [Theory]
    [InlineData("confirm", DeadlineState.Dismissed)]
    [InlineData("dismiss", DeadlineState.Done)]
    [InlineData("done", DeadlineState.Dismissed)]
    [InlineData("reopen", DeadlineState.Open)]
    public async Task AStepThatDoesNotFitTheState_IsAConflict_AndChangesNothing(string step, DeadlineState state)
    {
        var deadline = AddDeadline(_documents.Add(_current.Id, isPrivate: false));
        Put(deadline, state);

        var outcome = await StepAsync(step, deadline.Id);

        Assert.Equal(ChangeOutcome.Conflict, outcome);
        Assert.Equal((state, 0), (deadline.State, _documents.Saves));
        Assert.Equal([5836], _log.EventIds);
    }

    [Fact]
    public async Task AChosenEditor_MayChangeADeadlineOfASharedDocument()
    {
        var owner = Guid.CreateVersion7();
        var document = _documents.Add(owner, isPrivate: false);
        document.SetEditors(owner, [_current.Id]);
        var deadline = AddDeadline(document);

        Assert.Equal(ChangeOutcome.Changed, await _change.ConfirmAsync(deadline.Id, Ct));
    }

    [Fact]
    public async Task AMemberWhoOnlySeesTheDocument_IsForbidden()
    {
        var deadline = AddDeadline(_documents.Add(Guid.CreateVersion7(), isPrivate: false));

        Assert.Equal(ChangeOutcome.Forbidden, await _change.MarkDoneAsync(deadline.Id, Ct));
        Assert.Equal(ChangeOutcome.Forbidden, await _change.ChangeAsync(deadline.Id, Edit(), Ct));

        Assert.Equal((DeadlineState.Open, 0), (deadline.State, _documents.Saves));
    }

    [Fact]
    public async Task ADeadlineOfAnotherAccountsPrivateDocument_IsNotFound_EvenForAChosenEditor()
    {
        var owner = Guid.CreateVersion7();
        var document = _documents.Add(owner, isPrivate: true);
        document.SetEditors(owner, [_current.Id]);
        var deadline = AddDeadline(document);

        Assert.Equal(ChangeOutcome.NotFound, await _change.ConfirmAsync(deadline.Id, Ct));
        Assert.Equal(ChangeOutcome.NotFound, await _change.ConfirmAsync(Guid.CreateVersion7(), Ct));
        Assert.Equal(0, _documents.Saves);
    }

    [Fact]
    public async Task ARemovedAccount_IsToldItsSessionIsOver()
    {
        var deadline = AddDeadline(_documents.Add(_current.Id, isPrivate: false));
        _current.Exists = false;

        Assert.Equal(ChangeOutcome.AccountGone, await _change.ConfirmAsync(deadline.Id, Ct));
        Assert.Equal(ChangeOutcome.AccountGone, await _change.ConfirmAsync(Guid.CreateVersion7(), Ct));
        Assert.Equal(DeadlineState.Open, deadline.State);
    }

    [Fact]
    public async Task AnEdit_SetsTheValues_AndCountsAsConfirmed()
    {
        var deadline = AddDeadline(_documents.Add(_current.Id, isPrivate: false));
        var edit = new DeadlineEdit(DeadlineKind.Appointment, new DateOnly(2027, 1, 5), new TimeOnly(9, 30), "  Zahnarzt  ");

        Assert.Equal(ChangeOutcome.Changed, await _change.ChangeAsync(deadline.Id, edit, Ct));

        Assert.Equal((DeadlineKind.Appointment, new DateOnly(2027, 1, 5), new TimeOnly(9, 30), "Zahnarzt"), (deadline.Kind, deadline.DueDate, deadline.DueTime, deadline.What));
        Assert.False(deadline.IsAutomatic);
        Assert.Equal([5834], _log.EventIds);
    }

    [Fact]
    public async Task AnEdit_WithATimeForANonAppointment_OrALongDescription_IsInvalid_BeforeAnyLookup()
    {
        var deadline = AddDeadline(_documents.Add(_current.Id, isPrivate: false));

        var withTime = Edit() with { DueTime = new TimeOnly(9, 0) };
        var tooLong = Edit() with { What = new string('x', Deadline.MaxWhatLength + 1) };
        var unknown = Edit() with { Kind = (DeadlineKind)99 };

        Assert.Equal(ChangeOutcome.Invalid, await _change.ChangeAsync(deadline.Id, withTime, Ct));
        Assert.Equal(ChangeOutcome.Invalid, await _change.ChangeAsync(deadline.Id, tooLong, Ct));
        Assert.Equal(ChangeOutcome.Invalid, await _change.ChangeAsync(Guid.CreateVersion7(), unknown, Ct));
        Assert.Equal((DeadlineKind.Payment, 0), (deadline.Kind, _documents.Saves));
    }

    private static DeadlineEdit Edit() => new(DeadlineKind.Payment, s_due, null, "Rechnung zahlen");

    private Task<ChangeOutcome> StepAsync(string step, Guid id) => step switch
    {
        "confirm" => _change.ConfirmAsync(id, Ct),
        "dismiss" => _change.DismissAsync(id, Ct),
        "done" => _change.MarkDoneAsync(id, Ct),
        _ => _change.ReopenAsync(id, Ct),
    };

    private Deadline AddDeadline(Document document)
    {
        var deadline = Deadline.Recognize(document.Id, DeadlineKind.Payment, s_due, null, "Rechnung zahlen", null, s_now);
        _deadlines.Deadlines.Add(deadline);
        return deadline;
    }

    private static void Put(Deadline deadline, DeadlineState state)
    {
        switch (state)
        {
            case DeadlineState.Done:
                deadline.MarkDone(Guid.CreateVersion7(), s_now);
                break;
            case DeadlineState.Dismissed:
                deadline.Dismiss(s_now);
                break;
        }
    }
}
