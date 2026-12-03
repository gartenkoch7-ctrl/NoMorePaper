using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Application.Tests.Accounts;
using NoMorePaper.Application.Tests.Classification;
using NoMorePaper.Domain.Deadlines;
using Xunit;

namespace NoMorePaper.Application.Tests.Deadlines;

/// <summary>Adding a deadline by hand, and reading deadlines: rights, values, what the lists show.</summary>
public sealed class AddDeadlineTests
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
    private static readonly DeadlineEdit s_edit = new(DeadlineKind.Appointment, new DateOnly(2026, 12, 20), new TimeOnly(14, 0), "Elternabend");

    private readonly FakeDocumentFieldsStore _documents = new();
    private readonly FakeDeadlineStore _deadlines;
    private readonly FakeCurrentAccount _current = new();
    private readonly RecordingLogger<AddDeadline> _log = new();
    private readonly AddDeadline _add;

    public AddDeadlineTests()
    {
        _deadlines = new FakeDeadlineStore(_documents);
        _add = new AddDeadline(_deadlines, _documents, _current, new FixedClock(s_now), _log);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheOwner_AddsADeadline_ThatIsConfirmedFromTheStart()
    {
        var document = _documents.Add(_current.Id, isPrivate: true);

        var added = await _add.AddAsync(document.Id, s_edit, Ct);

        Assert.Equal(ChangeOutcome.Changed, added.Outcome);
        var deadline = Assert.Single(_deadlines.Deadlines);
        Assert.Equal((document.Id, DeadlineSource.Manual, false), (deadline.DocumentId, deadline.Source, deadline.IsAutomatic));
        Assert.Equal((DeadlineKind.Appointment, new TimeOnly(14, 0), "Elternabend"), (deadline.Kind, deadline.DueTime, deadline.What));
        Assert.Equal(deadline.Id, added.Deadline?.Deadline.Id);
        Assert.Equal(1, _documents.Saves);
        Assert.Equal([5835], _log.EventIds);
    }

    [Fact]
    public async Task ExactlyWhatWasRecognized_ConfirmsTheOpenAutomaticDeadline_InsteadOfASecondOne()
    {
        var document = _documents.Add(_current.Id, isPrivate: false);
        var automatic = Deadline.Recognize(document.Id, s_edit.Kind, s_edit.DueDate, s_edit.DueTime, "elternabend", null, s_now);
        _deadlines.Deadlines.Add(automatic);

        var added = await _add.AddAsync(document.Id, s_edit, Ct);

        Assert.Equal(ChangeOutcome.Changed, added.Outcome);
        Assert.Same(automatic, Assert.Single(_deadlines.Deadlines));
        Assert.Equal(automatic.Id, added.Deadline?.Deadline.Id);
        Assert.Equal((false, DeadlineSource.Recognized, "Elternabend"), (automatic.IsAutomatic, automatic.Source, automatic.What));
        Assert.Equal(1, _documents.Saves);
        Assert.Equal([5839], _log.EventIds);
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData(null, "  ", true)]
    [InlineData(null, "Elternabend", false)]
    [InlineData("Elternabend", null, false)]
    public async Task ADescriptionOnOneSideOnly_MayBeAnotherMatter(string? recognized, string? entered, bool confirmed)
    {
        var document = _documents.Add(_current.Id, isPrivate: false);
        var automatic = Deadline.Recognize(document.Id, s_edit.Kind, s_edit.DueDate, s_edit.DueTime, recognized, null, s_now);
        _deadlines.Deadlines.Add(automatic);

        var added = await _add.AddAsync(document.Id, s_edit with { What = entered }, Ct);

        Assert.Equal(confirmed, automatic.Id == added.Deadline?.Deadline.Id);
        Assert.Equal((confirmed ? 1 : 2, !confirmed, recognized), (_deadlines.Deadlines.Count, automatic.IsAutomatic, automatic.What));
    }

    [Fact]
    public async Task ASecondDeadline_IsAdded_WhenTimeOrDescriptionDiffer_OrBesideAConfirmedDoneOrDismissedOne()
    {
        var document = _documents.Add(_current.Id, isPrivate: false);
        var morning = Deadline.Recognize(document.Id, s_edit.Kind, s_edit.DueDate, new TimeOnly(9, 0), "Elternabend", null, s_now);
        var allDay = Deadline.Recognize(document.Id, s_edit.Kind, s_edit.DueDate, null, "Elternabend", null, s_now);
        var rent = Deadline.Recognize(document.Id, DeadlineKind.Payment, s_edit.DueDate, null, "Miete", null, s_now);
        var confirmed = Deadline.Recognize(document.Id, DeadlineKind.Submission, s_edit.DueDate, null, null, null, s_now);
        confirmed.Confirm(s_now);
        var done = Deadline.Recognize(document.Id, DeadlineKind.Other, s_edit.DueDate, null, null, null, s_now);
        done.MarkDone(_current.Id, s_now);
        var dismissed = Deadline.Recognize(document.Id, DeadlineKind.Expiry, s_edit.DueDate, null, null, null, s_now);
        dismissed.Dismiss(s_now);
        _deadlines.Deadlines.AddRange([morning, allDay, rent, confirmed, done, dismissed]);

        await _add.AddAsync(document.Id, s_edit, Ct);
        await _add.AddAsync(document.Id, new DeadlineEdit(DeadlineKind.Payment, s_edit.DueDate, null, "Nebenkosten"), Ct);
        foreach (var kind in new[] { DeadlineKind.Submission, DeadlineKind.Other, DeadlineKind.Expiry })
        {
            await _add.AddAsync(document.Id, new DeadlineEdit(kind, s_edit.DueDate, null, null), Ct);
        }

        Assert.Equal(11, _deadlines.Deadlines.Count);
        Assert.All(new[] { morning, allDay, rent }, deadline => Assert.True(deadline.IsAutomatic));
        Assert.Equal("Miete", rent.What);
        Assert.Equal([5835, 5835, 5835, 5835, 5835], _log.EventIds);
    }

    [Fact]
    public async Task AMemberWhoOnlySeesTheDocument_IsForbidden_AndAnotherAccountsPrivateOneIsNotFound()
    {
        var shared = _documents.Add(Guid.CreateVersion7(), isPrivate: false);
        var secret = _documents.Add(Guid.CreateVersion7(), isPrivate: true);

        Assert.Equal(ChangeOutcome.Forbidden, (await _add.AddAsync(shared.Id, s_edit, Ct)).Outcome);
        Assert.Equal(ChangeOutcome.NotFound, (await _add.AddAsync(secret.Id, s_edit, Ct)).Outcome);
        Assert.Equal(ChangeOutcome.NotFound, (await _add.AddAsync(Guid.CreateVersion7(), s_edit, Ct)).Outcome);

        Assert.Empty(_deadlines.Deadlines);
    }

    [Fact]
    public async Task InvalidValues_AreRefused_BeforeTheDocumentIsLookedUp()
    {
        var document = _documents.Add(_current.Id, isPrivate: false);

        Assert.Equal(ChangeOutcome.Invalid, (await _add.AddAsync(document.Id, s_edit with { Kind = DeadlineKind.Payment }, Ct)).Outcome);
        Assert.Equal(ChangeOutcome.Invalid, (await _add.AddAsync(Guid.CreateVersion7(), s_edit with { What = new string('x', 81) }, Ct)).Outcome);
        Assert.Equal(ChangeOutcome.Invalid, (await _add.AddAsync(document.Id, s_edit with { DueDate = default }, Ct)).Outcome);
        Assert.Equal(ChangeOutcome.Invalid, (await _add.AddAsync(document.Id, s_edit with { DueDate = new DateOnly(2200, 1, 1) }, Ct)).Outcome);
        Assert.Empty(_deadlines.Deadlines);
    }

    [Fact]
    public async Task ARemovedAccount_IsToldItsSessionIsOver()
    {
        var document = _documents.Add(_current.Id, isPrivate: false);
        _current.Exists = false;

        Assert.Equal(ChangeOutcome.AccountGone, (await _add.AddAsync(document.Id, s_edit, Ct)).Outcome);
    }

    [Fact]
    public async Task Upcoming_UsesTheUtcDayOfTheClock_AndTheDocumentListAnswersNullForAHiddenDocument()
    {
        var mine = _documents.Add(_current.Id, isPrivate: true);
        var secret = _documents.Add(Guid.CreateVersion7(), isPrivate: true);
        _deadlines.Deadlines.Add(Deadline.Recognize(mine.Id, DeadlineKind.Payment, new DateOnly(2026, 12, 3), null, null, null, s_now));
        _deadlines.Deadlines.Add(Deadline.Recognize(mine.Id, DeadlineKind.Payment, new DateOnly(2026, 11, 20), null, null, null, s_now));
        var upcoming = await new GetUpcomingDeadlines(_deadlines, _current, new FixedClock(s_now)).GetAsync(Ct);
        var listing = new ListDocumentDeadlines(_deadlines, _current);

        Assert.Equal((1, 1), (upcoming.Overdue, upcoming.Next.Count));
        Assert.Equal(2, (await listing.ListAsync(mine.Id, Ct))?.Count);
        Assert.Null(await listing.ListAsync(secret.Id, Ct));
    }
}
