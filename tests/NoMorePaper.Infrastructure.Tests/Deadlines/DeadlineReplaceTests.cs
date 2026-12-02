using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Infrastructure.Tests.Persistence;
using NoMorePaper.Infrastructure.Tests.Processing;
using Xunit;
using static NoMorePaper.Infrastructure.Tests.Deadlines.DeadlineQueueData;

namespace NoMorePaper.Infrastructure.Tests.Deadlines;

/// <summary>What a new answer of the deadline stage replaces (ADR-0028, "Ersetzen").</summary>
[Collection(SharedPostgres.Name)]
public sealed class DeadlineReplaceTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset s_start = QueueDatabase.Start;

    private static readonly DateOnly s_due = new(2026, 12, 15);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Complete_ReplacesOpenAutomaticDeadlines_AndKeepsWhatSomebodyTouched_OrWasFoundAgain()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_replace");
        var id = await DeadlineJobAsync(data);
        var automatic = Found(id, DeadlineKind.Payment, s_due);
        var confirmed = Found(id, DeadlineKind.Cancellation, new DateOnly(2027, 3, 31));
        confirmed.Confirm(s_start);
        var dismissed = Found(id, DeadlineKind.Objection, new DateOnly(2026, 12, 20));
        dismissed.Dismiss(s_start);
        var manual = Deadline.CreateManual(id, DeadlineKind.Other, new DateOnly(2026, 12, 1), null, "Anrufen", s_start);
        var again = Found(id, DeadlineKind.Submission, new DateOnly(2026, 12, 10));

        // Further back than the checks accept a day: an answer can never find it again.
        var overdue = Found(id, DeadlineKind.Expiry, new DateOnly(2026, 8, 1));
        await AddAsync(data, automatic, confirmed, dismissed, manual, again, overdue);
        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;

        Assert.True(await queue.CompleteDeadlinesAsync(
            claim,
            [
                Found(id, DeadlineKind.Payment, s_due.AddDays(1)),
                Found(id, DeadlineKind.Cancellation, new DateOnly(2027, 3, 31)),
                Found(id, DeadlineKind.Objection, new DateOnly(2026, 12, 20)),
                Found(id, DeadlineKind.Submission, new DateOnly(2026, 12, 10)),
                Found(Guid.CreateVersion7(), DeadlineKind.Payment, s_due),
            ],
            Ct));

        var stored = await DeadlinesAsync(data, id);
        Assert.DoesNotContain(stored, deadline => deadline.Id == automatic.Id);
        Assert.Contains(stored, deadline => deadline.Id == again.Id);
        Assert.Contains(stored, deadline => deadline.Id == overdue.Id);
        Assert.Equal(
            [
                (DeadlineKind.Payment, s_due.AddDays(1), DeadlineState.Open),
                (DeadlineKind.Cancellation, new DateOnly(2027, 3, 31), DeadlineState.Open),
                (DeadlineKind.Expiry, new DateOnly(2026, 8, 1), DeadlineState.Open),
                (DeadlineKind.Objection, new DateOnly(2026, 12, 20), DeadlineState.Dismissed),
                (DeadlineKind.Submission, new DateOnly(2026, 12, 10), DeadlineState.Open),
                (DeadlineKind.Other, new DateOnly(2026, 12, 1), DeadlineState.Open),
            ],
            stored.OrderBy(deadline => deadline.Kind).Select(deadline => (deadline.Kind, deadline.DueDate, deadline.State)));
    }

    [Fact]
    public async Task Complete_ReplacesAnAutomaticDeadline_FoundAgainWithOtherValues()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_replace_values");
        var id = await DeadlineJobAsync(data);
        var withoutTime = Found(id, DeadlineKind.Appointment, new DateOnly(2026, 12, 3));
        await AddAsync(data, withoutTime);
        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;

        Assert.True(await queue.CompleteDeadlinesAsync(claim, [Found(id, DeadlineKind.Appointment, new DateOnly(2026, 12, 3), new TimeOnly(9, 30))], Ct));

        var stored = Assert.Single(await DeadlinesAsync(data, id));
        Assert.NotEqual(withoutTime.Id, stored.Id);
        Assert.Equal(new TimeOnly(9, 30), stored.DueTime);
    }
}
