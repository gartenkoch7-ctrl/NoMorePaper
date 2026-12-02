using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Documents;
using NoMorePaper.Application.Editing;
using NoMorePaper.Application.Processing;
using NoMorePaper.Domain.Editing;
using NoMorePaper.Infrastructure.Editing;
using NoMorePaper.Infrastructure.Tests.Persistence;
using NoMorePaper.Infrastructure.Tests.Processing;
using Xunit;
using static NoMorePaper.Infrastructure.Tests.Deadlines.DeadlineQueueData;
using static NoMorePaper.Infrastructure.Tests.Editing.EditStageData;

namespace NoMorePaper.Infrastructure.Tests.Deadlines;

/// <summary>The deadline stage after an edit and after OCR, also for confirmed fields (ADR-0028).</summary>
[Collection(SharedPostgres.Name)]
public sealed class DeadlineEditTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnEdit_TakesOverAWaitingDeadlineJob_WithoutRecognition_AndTheDeadlinesFollowIt()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_edit");
        var id = await DeadlineJobAsync(data);
        await using (var db = data.Context())
        {
            await new EfDocumentEdits(db).SaveAsync(new DocumentEdit(id, EditKind.Pages, "{}", QueueDatabase.Owner, QueueDatabase.Start, false), Ct);
            Assert.True(await data.Queue(db).EnqueueEditAsync(id, recognizeAfter: false, Ct));
        }

        Assert.Equal(JobStage.Edit, (await data.JobAsync(id))?.Stage);
        Assert.False((await EditAsync(data, id))!.RecognizeAfter);
        await FinishAsync(data);

        Assert.Equal((JobStage.Deadlines, 0), ((await data.JobAsync(id))!.Stage, (await data.JobAsync(id))!.Attempt));
    }

    [Fact]
    public async Task AGivenUpEdit_ThatTookOverADeadlineJob_GivesItBack()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_edit_given_back");
        var id = await DeadlineJobAsync(data);
        await using var db = data.Context();
        await new EfDocumentEdits(db).SaveAsync(new DocumentEdit(id, EditKind.Pages, "{}", QueueDatabase.Owner, QueueDatabase.Start, false), Ct);
        Assert.True(await data.Queue(db).EnqueueEditAsync(id, recognizeAfter: false, Ct));
        var claim = (await data.Queue(db).ClaimNextAsync(QueueDatabase.LockFor, Ct))!;

        Assert.Equal(FailureOutcome.GivenUp, (await data.Queue(db).FailAsync(claim, "plan", permanent: true, QueueDatabase.Start, Ct)).Outcome);

        Assert.Equal(JobStage.Deadlines, (await data.JobAsync(id))?.Stage);
    }

    [Fact]
    public async Task AnEdit_TakesOverARunningDeadlineJob_WhoseWorkerLosesItsClaim()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_edit_running");
        var id = await DeadlineJobAsync(data);
        await using var worker = data.Context();
        var running = (await data.Queue(worker).ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        await using (var db = data.Context())
        {
            await new EfDocumentEdits(db).SaveAsync(new DocumentEdit(id, EditKind.Pages, "{}", QueueDatabase.Owner, QueueDatabase.Start, false), Ct);
            Assert.True(await data.Queue(db).EnqueueEditAsync(id, recognizeAfter: false, Ct));
        }

        Assert.False(await data.Queue(worker).CompleteDeadlinesAsync(running, [Found(id, Domain.Deadlines.DeadlineKind.Payment, new DateOnly(2026, 12, 15))], Ct));

        Assert.Equal((JobStage.Edit, (Guid?)null), ((await data.JobAsync(id))!.Stage, (await data.JobAsync(id))!.ClaimId));
        Assert.Empty(await DeadlinesAsync(data, id));
    }

    [Fact]
    public async Task AConfirmedScannedDocument_GetsItsDeadlinesAgain_AfterAnEdit_AndTheBacklogIfThatIsGivenUp()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_edit_confirmed");
        var document = await DoneAsync(data);
        await ConfirmAsync(data, document.Id, scanned: true);
        var claim = await ClaimedEditAsync(data, document.Id, recognizeAfter: true);

        await using (var db = data.Context())
        {
            Assert.True(await data.Queue(db).FinishEditAsync(claim, Ct));
        }

        Assert.Equal(JobStage.Deadlines, (await data.JobAsync(document.Id))?.Stage);
        Assert.Null((await data.DocumentAsync(document.Id)).DeadlineScanAt);
        await using (var db = data.Context())
        {
            await db.ProcessingJobs.Where(job => job.DocumentId == document.Id).ExecuteDeleteAsync(Ct);
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO document_pages (document_id, page, head, probably_blank, had_text_layer) VALUES ({document.Id}, 1, 'Zahlbar', false, false)", Ct);
            Assert.Equal(1, await data.Queue(db).EnqueueDeadlineBacklogAsync(30, QueueDatabase.Start.AddYears(-1), QueueDatabase.Start, Ct));
        }
    }

    [Fact]
    public async Task AnEdit_ThatLeavesNoText_RemovesTheAutomaticDeadlines_WithoutAJob()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_edit_no_text");
        var document = await DoneAsync(data);
        var automatic = Found(document.Id, Domain.Deadlines.DeadlineKind.Payment, new DateOnly(2026, 12, 15));
        var manual = Domain.Deadlines.Deadline.CreateManual(
            document.Id, Domain.Deadlines.DeadlineKind.Other, new DateOnly(2026, 12, 20), null, "Selbst", QueueDatabase.Start);
        await AddAsync(data, automatic, manual);
        var claim = await ClaimedEditAsync(data, document.Id, recognizeAfter: true);
        await using (var db = data.Context())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE documents SET content_text = '' WHERE id = {document.Id}", Ct);
            Assert.True(await data.Queue(db).FinishEditAsync(claim, Ct));
        }

        Assert.Null(await data.JobAsync(document.Id));
        Assert.Equal([manual.Id], (await DeadlinesAsync(data, document.Id)).Select(deadline => deadline.Id));
        Assert.NotNull((await data.DocumentAsync(document.Id)).DeadlineScanAt);
    }

    [Fact]
    public async Task APageAnalysis_OfARecognizedDocumentNeverLookedAt_MovesOnToTheDeadlines()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_page_analysis");
        var document = await DoneAsync(data);
        await ConfirmAsync(data, document.Id);
        await using var db = data.Context();
        var queue = data.Queue(db);
        Assert.Equal(1, await queue.EnqueuePageBacklogAsync(20, QueueDatabase.Start, Ct));
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;

        Assert.True(await queue.CompleteAnalysisAsync(claim, [new PageInfo(1, "Zahlbar", false, true)], Ct));

        Assert.Equal(JobStage.Deadlines, (await data.JobAsync(document.Id))?.Stage);
    }

    [Fact]
    public async Task AGivenUpEdit_OfATextLookedAtAlready_LeavesNoDeadlineStage()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_edit_given_up");
        var document = await DoneAsync(data);
        await ConfirmAsync(data, document.Id, scanned: true);
        var claim = await ClaimedEditAsync(data, document.Id, recognizeAfter: false);
        await using var db = data.Context();

        Assert.Equal(FailureOutcome.GivenUp, (await data.Queue(db).FailAsync(claim, "plan", permanent: true, QueueDatabase.Start, Ct)).Outcome);

        Assert.Null(await data.JobAsync(document.Id));
        Assert.NotNull((await data.DocumentAsync(document.Id)).DeadlineScanAt);
    }

    [Fact]
    public async Task ConfirmedFields_SkipRecognitionAfterOcr_ButNotTheDeadlines()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_ocr_confirmed");
        var id = await data.AddQueuedDocumentAsync(QueueDatabase.Start);
        await ConfirmAsync(data, id);
        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        await queue.StartAsync(claim, Ct);

        Assert.True(await queue.CompleteAsync(claim, "Zahlbar bis 15.12.2026", new StoredFile(1, QueueDatabase.Sha256), [new PageInfo(1, "Zahlbar", false, false)], Ct));

        Assert.Equal(JobStage.Deadlines, (await data.JobAsync(id))?.Stage);
    }

    private static async Task ConfirmAsync(QueueDatabase data, Guid id, bool scanned = false)
    {
        await using var app = data.Context();
        var document = await app.Documents.SingleAsync(found => found.Id == id, Ct);
        document.Confirm(QueueDatabase.Owner);
        if (scanned)
        {
            document.MarkDeadlinesScanned(QueueDatabase.Start);
        }

        await app.SaveChangesAsync(Ct);
    }

    private static async Task FinishAsync(QueueDatabase data)
    {
        await using var db = data.Context();
        var claim = (await data.Queue(db).ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        Assert.Equal(JobStage.Edit, claim.Stage);
        Assert.True(await data.Queue(db).FinishEditAsync(claim, Ct));
    }
}
