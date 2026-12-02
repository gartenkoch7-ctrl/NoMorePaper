using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Documents;
using NoMorePaper.Application.Editing;
using NoMorePaper.Application.Processing;
using NoMorePaper.Application.Recognition;
using NoMorePaper.Domain.Classification;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Infrastructure.Tests.Persistence;
using NoMorePaper.Infrastructure.Tests.Processing;
using Xunit;
using static NoMorePaper.Infrastructure.Tests.Deadlines.DeadlineQueueData;

namespace NoMorePaper.Infrastructure.Tests.Deadlines;

/// <summary>The deadline stage in the queue: after recognition, also for confirmed fields (ADR-0028).</summary>
[Collection(SharedPostgres.Name)]
public sealed class JobQueueDeadlinesTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset s_start = QueueDatabase.Start;

    private static readonly DateOnly s_due = new(2026, 12, 15);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AJob_GoesFromOcr_OverRecognition_ToDeadlines_AndEndsThere()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_flow");
        var id = await data.AddQueuedDocumentAsync(s_start);
        await using (var db = data.Context())
        {
            var queue = data.Queue(db);
            var ocr = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
            await queue.StartAsync(ocr, Ct);
            Assert.True(await queue.CompleteAsync(ocr, "Zahlbar bis 15.12.2026", new StoredFile(1, QueueDatabase.Sha256), [new PageInfo(1, "Zahlbar", false, false)], Ct));
        }

        // Each attempt in a scope of its own, as the Worker runs them.
        await using (var db = data.Context())
        {
            var queue = data.Queue(db);
            var recognition = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
            Assert.Equal(JobStage.Recognition, recognition.Stage);
            Assert.Equal(RecognitionCommit.Classified, await queue.CompleteRecognitionAsync(recognition, Fields, wasPrivate: false, QueueDatabase.Owner, Ct));
        }

        await using var other = data.Context();
        var deadlines = data.Queue(other);
        Assert.Null(await deadlines.ClaimNextAsync(QueueDatabase.LockFor, includeLlmStages: false, Ct));
        var claim = (await deadlines.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        Assert.Equal(JobStage.Deadlines, claim.Stage);
        data.Time.Now = s_start.AddMinutes(3);

        Assert.True(await deadlines.CompleteDeadlinesAsync(claim, [Found(id, DeadlineKind.Payment, s_due)], Ct));

        Assert.Null(await data.JobAsync(id));
        Assert.Equal(s_start.AddMinutes(3), (await data.DocumentAsync(id)).DeadlineScanAt);
        var stored = Assert.Single(await DeadlinesAsync(data, id));
        Assert.Equal((DeadlineKind.Payment, s_due, true), (stored.Kind, stored.DueDate, stored.IsAutomatic));
    }

    [Fact]
    public async Task ConfirmedFields_StillGetTheirDeadlines()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_confirmed");
        var id = await data.AddRecognitionJobAsync(s_start);
        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        await using (var app = data.Context())
        {
            (await app.Documents.SingleAsync(document => document.Id == id, Ct)).Confirm(QueueDatabase.Owner);
            await app.SaveChangesAsync(Ct);
        }

        await queue.CompleteRecognitionAsync(claim, Fields, wasPrivate: false, QueueDatabase.Owner, Ct);

        Assert.Equal(JobStage.Deadlines, (await data.JobAsync(id))?.Stage);
    }

    [Fact]
    public async Task Complete_ChangesNothing_WhenTheClaimIsLost()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_lost");
        var id = await DeadlineJobAsync(data);
        await using var db = data.Context();
        var queue = data.Queue(db);
        var stale = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        Assert.True(await queue.ReleaseAsync(stale, Ct));

        Assert.False(await queue.CompleteDeadlinesAsync(stale, [Found(id, DeadlineKind.Payment, s_due)], Ct));

        Assert.Empty(await DeadlinesAsync(data, id));
        Assert.Null((await data.DocumentAsync(id)).DeadlineScanAt);
        Assert.Equal(JobStage.Deadlines, (await data.JobAsync(id))?.Stage);
    }

    [Fact]
    public async Task AChangeOfOwnerDuringTheDeadlines_SendsTheJobBackToRecognition()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_requeue");
        var id = await DeadlineJobAsync(data);
        await using var db = data.Context();
        var queue = data.Queue(db);
        var running = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;

        await using (var app = data.Context())
        {
            Assert.True(await data.Queue(app).RequeueRecognitionAsync(id, Ct));
        }

        var job = await data.JobAsync(id);
        Assert.Equal((JobStage.Recognition, 0, (Guid?)null), (job!.Stage, job.Attempt, job.ClaimId));
        Assert.False(await queue.CompleteDeadlinesAsync(running, [Found(id, DeadlineKind.Payment, s_due)], Ct));
    }

    [Fact]
    public async Task GivingUp_RemovesOnlyTheJob()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_give_up");
        var id = await DeadlineJobAsync(data);
        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;

        var failure = await queue.FailAsync(claim, "InvalidDataException: no JSON", permanent: true, s_start, Ct);

        Assert.Equal(FailureOutcome.GivenUp, failure.Outcome);
        Assert.Null(await data.JobAsync(id));
        var document = await data.DocumentAsync(id);
        Assert.Equal((ProcessingState.Done, RecognitionState.Automatic, (DateTimeOffset?)null), (document.State, document.Recognition, document.DeadlineScanAt));
    }

    [Fact]
    public async Task AGivenUpRecognition_OfTextLookedAtForDeadlinesAlready_RemovesTheJob()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_recognition_given_up");
        var id = await data.AddRecognitionJobAsync(s_start);
        await using (var setup = data.Context())
        {
            (await setup.Documents.SingleAsync(document => document.Id == id, Ct)).MarkDeadlinesScanned(s_start);
            await setup.SaveChangesAsync(Ct);
        }

        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;

        Assert.Equal(FailureOutcome.GivenUp, (await queue.FailAsync(claim, "TimeoutException", permanent: true, s_start, Ct)).Outcome);
        Assert.Null(await data.JobAsync(id));
    }

    [Fact]
    public async Task AGivenUpRecognition_OfANewText_MovesOnToTheDeadlines_WhateverItsAge()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_recognition_given_up_old");
        var id = await data.AddRecognitionJobAsync(s_start);
        await using var db = data.Context();
        await db.Database.ExecuteSqlAsync($"UPDATE documents SET received_at = {s_start.AddYears(-2)} WHERE id = {id}", Ct);
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;

        Assert.Equal(FailureOutcome.GivenUp, (await queue.FailAsync(claim, "TimeoutException", permanent: true, s_start, Ct)).Outcome);
        Assert.Equal(JobStage.Deadlines, (await data.JobAsync(id))?.Stage);
    }

    [Fact]
    public async Task ReadCorrespondent_NamesTheSender_ForTheClaimOnly()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_correspondent");
        var sender = Correspondent.Create("Stadtwerke Musterstadt", QueueDatabase.Owner, s_start);
        await using (var setup = data.Context())
        {
            setup.Correspondents.Add(sender);
            await setup.SaveChangesAsync(Ct);
        }

        await DeadlineJobAsync(data, new DocumentFields("Stromrechnung", sender.Id, null, null, null, null, []));
        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;

        Assert.Equal("Stadtwerke Musterstadt", await queue.ReadCorrespondentAsync(claim, Ct));
        Assert.True(await queue.ReleaseAsync(claim, Ct));
        Assert.Null(await queue.ReadCorrespondentAsync(claim, Ct));
    }
}
