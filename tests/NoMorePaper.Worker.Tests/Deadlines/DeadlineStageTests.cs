using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Application.Processing;
using NoMorePaper.Application.Recognition;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Worker.Deadlines;
using NoMorePaper.Worker.Tests.Persistence;
using NoMorePaper.Worker.Tests.Processing;
using Xunit;

namespace NoMorePaper.Worker.Tests.Deadlines;

/// <summary>The deadline stage after recognition, with a fake LLM on a real database (ADR-0028).</summary>
[Collection(SharedPostgres.Name)]
public sealed class DeadlineStageTests(PostgresFixture postgres)
{
    private const string Invoice = """
        Stadtwerke München GmbH, Emmy-Noether-Str. 2, 80992 München
        Rechnung Strom November 2026, München, 01.11.2026
        Bitte überweisen Sie 84,20 EUR bis zum 15.12.2026.
        """;

    private static readonly DateTimeOffset s_start = ProcessorHarness.Start;

    private static readonly DateOnly s_due = new(2026, 12, 15);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Upload_GetsItsDeadlines_AfterRecognition()
    {
        await using var harness = await InvoiceAsync("deadlines_upload");
        harness.Deadlines.Behavior = FakeDeadlineAssessor.Answers(
            new DeadlineCandidate(DeadlineKind.Payment, s_due, null, null, null, null, "Rechnung bezahlen", new Money(84.2m, "EUR")));
        var id = await harness.AddQueuedDocumentAsync();

        Assert.Equal(3, await harness.ProcessAllAsync());

        var deadline = Assert.Single(await DeadlinesAsync(harness, id));
        Assert.Equal((DeadlineKind.Payment, s_due, "Rechnung bezahlen", 84.2m, true), (deadline.Kind, deadline.DueDate, deadline.What, deadline.Amount?.Value, deadline.IsAutomatic));
        Assert.Equal(s_start, (await harness.DocumentAsync(id)).DeadlineScanAt);
        Assert.Null(await harness.JobAsync(id));
        var request = Assert.Single(harness.Deadlines.Requests);
        Assert.Contains("bis zum 15.12.2026", request.Excerpts, StringComparison.Ordinal);
        Assert.Equal(("Stadtwerke München", new DateOnly(2026, 11, 1)), (request.Correspondent, request.DocumentDate));
    }

    [Fact]
    public async Task ADocumentWithoutSignalWords_IsDoneWithoutAskingTheModel()
    {
        await using var harness = await InvoiceAsync("deadlines_no_hints");
        harness.Ocr.Behavior = FakeOcrEngine.Recognizes(RecognitionStageTests.Letter);
        var id = await harness.AddQueuedDocumentAsync();

        Assert.Equal(3, await harness.ProcessAllAsync());

        Assert.Empty(harness.Deadlines.Requests);
        Assert.Empty(await DeadlinesAsync(harness, id));
        Assert.Equal(s_start, (await harness.DocumentAsync(id)).DeadlineScanAt);
    }

    [Fact]
    public async Task ADayTheTextDoesNotName_IsDropped()
    {
        await using var harness = await InvoiceAsync("deadlines_checks");
        harness.Deadlines.Behavior = FakeDeadlineAssessor.Answers(
            new DeadlineCandidate(DeadlineKind.Payment, new DateOnly(2026, 12, 24), null, null, null, null, null, null),
            new DeadlineCandidate(null, s_due, null, null, null, null, null, null));
        var id = await harness.AddQueuedDocumentAsync();

        await harness.ProcessAllAsync();

        Assert.Empty(await DeadlinesAsync(harness, id));
        Assert.Null(await harness.JobAsync(id));
    }

    [Fact]
    public async Task ABusyModel_HandsTheJobBack_WithoutCountingTheAttempt()
    {
        await using var harness = await InvoiceAsync("deadlines_busy");
        harness.Deadlines.Behavior = FakeDeadlineAssessor.Throws(new LlmBusyException());
        var id = await harness.AddQueuedDocumentAsync();
        Assert.True(await harness.Processor.ProcessNextAsync(Ct));
        Assert.True(await harness.Processor.ProcessNextAsync(Ct));

        Assert.True(await harness.Processor.ProcessNextAsync(Ct));

        var job = await harness.JobAsync(id);
        Assert.Equal((JobStage.Deadlines, 0, (Guid?)null), (job!.Stage, job.Attempt, job.ClaimId));
        Assert.Single(harness.Deadlines.Requests);
    }

    [Fact]
    public async Task FailedAttempts_AreRetried_ThenTheStageGivesUp_AndTheFieldsStay()
    {
        await using var harness = await InvoiceAsync("deadlines_give_up");
        harness.Deadlines.Behavior = FakeDeadlineAssessor.Throws(new RecognitionException("LLM service answered 500"));
        var id = await harness.AddQueuedDocumentAsync();

        Assert.Equal(3, await harness.ProcessAllAsync());
        var job = await harness.JobAsync(id);
        Assert.Equal((JobStage.Deadlines, 1, s_start.AddMinutes(1)), (job!.Stage, job.Attempt, job.NextAttemptAt));
        Assert.Equal("RecognitionException: LLM service answered 500", job.LastError);

        foreach (var minutes in new[] { 1, 6, 36 })
        {
            harness.Time.Now = s_start.AddMinutes(minutes);
            Assert.Equal(1, await harness.ProcessAllAsync());
        }

        Assert.Null(await harness.JobAsync(id));
        var document = await harness.DocumentAsync(id);
        Assert.Equal((ProcessingState.Done, RecognitionState.Automatic, null, null), (document.State, document.Recognition, document.FailureReason, document.DeadlineScanAt));
        Assert.Equal(4, harness.Deadlines.Requests.Count);
    }

    [Fact]
    public async Task TheBacklog_IsQueuedAtTheStart_AfterEveryOtherJob()
    {
        await using var harness = await InvoiceAsync("deadlines_backlog");
        var old = await harness.AddDoneDocumentAsync(ProcessorHarness.Owner, isPrivate: false, Invoice, (_, document) =>
        {
            document.Classify(new DocumentFields("Rechnung", null, null, null, null, null, []));
            return Task.CompletedTask;
        });
        await using (var db = harness.OtherWorkerContext())
        {
            // Documents without page information are left to the page backlog.
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO document_pages (document_id, page, head, probably_blank, had_text_layer) VALUES ({old.Id}, 1, 'Rechnung', false, false)", Ct);
        }

        var log = new RecordingLogger<DeadlineBacklogStartup>();
        using var startup = new DeadlineBacklogStartup(harness.Scopes, harness.Time, log);

        await startup.StartAsync(Ct);
        await startup.ExecuteTask!.WaitAsync(Ct);

        var job = await harness.JobAsync(old.Id);
        Assert.Equal((JobStage.Deadlines, EnqueueDeadlineBacklog.Priority), (job!.Stage, job.Priority));
        Assert.Equal([2750], log.EventIds);
        Assert.Equal(1, await harness.ProcessAllAsync());
        Assert.Single(harness.Deadlines.Requests);
    }

    // OCR reads the invoice, recognition names its sender and date.
    private async Task<ProcessorHarness> InvoiceAsync(string database)
    {
        var harness = await ProcessorHarness.CreateAsync(postgres, database);
        harness.Ocr.Behavior = FakeOcrEngine.Recognizes(Invoice);
        harness.Recognizer.Answer = RecognitionStageTests.Answer;
        return harness;
    }

    private static async Task<List<Deadline>> DeadlinesAsync(ProcessorHarness harness, Guid id)
    {
        await using var db = harness.OtherWorkerContext();
        return await db.Deadlines.AsNoTracking().Where(deadline => deadline.DocumentId == id).ToListAsync(Ct);
    }
}
