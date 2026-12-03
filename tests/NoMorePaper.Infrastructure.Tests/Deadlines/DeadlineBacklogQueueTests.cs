using NoMorePaper.Application.Processing;
using Microsoft.EntityFrameworkCore;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Infrastructure.Processing;
using NoMorePaper.Infrastructure.Tests.Persistence;
using NoMorePaper.Infrastructure.Tests.Processing;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Deadlines;

/// <summary>The deadline backlog (ADR-0028, F7): documents of the last months that were never looked at for deadlines.</summary>
[Collection(SharedPostgres.Name)]
public sealed class DeadlineBacklogQueueTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset s_start = QueueDatabase.Start;

    private static readonly DateTimeOffset s_since = s_start.AddMonths(-12);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Backlog_QueuesRecognizedDocumentsOfTheLastMonths_NotYetScanned_WithoutAJob()
    {
        var data = await QueueDatabase.CreateAsync(postgres, "queue_deadlines_backlog");
        var wanted = await AddAsync(data, s_start.AddDays(-3));
        var atTheLimit = await AddAsync(data, s_since);
        var older = await AddAsync(data, s_since.AddDays(-1));
        var scanned = await AddAsync(data, s_start, document => document.MarkDeadlinesScanned(s_start));
        var trashed = await AddAsync(data, s_start, document => document.MoveToTrash(QueueDatabase.Owner, s_start));
        var unrecognized = await AddAsync(data, s_start, recognized: false);
        var empty = await AddAsync(data, s_start, text: " ");
        var busy = await AddAsync(data, s_start);
        var withoutPages = await AddAsync(data, s_start, pages: false);
        await using var db = data.Context();
        db.ProcessingJobs.Add(new ProcessingJob { DocumentId = busy, Stage = JobStage.Edit, NextAttemptAt = s_start });
        await db.SaveChangesAsync(Ct);

        Assert.Equal(2, await data.Queue(db).EnqueueDeadlineBacklogAsync(30, s_since, s_start, Ct));

        foreach (var id in new[] { wanted, atTheLimit })
        {
            var job = await data.JobAsync(id);
            Assert.Equal((JobStage.Deadlines, 30, 0, s_start), (job!.Stage, job.Priority, job.Attempt, job.NextAttemptAt));
        }

        // A document without pages is left to the page backlog, whose analysis moves on to the deadlines.
        foreach (var id in new[] { older, scanned, trashed, unrecognized, empty, withoutPages })
        {
            Assert.Null(await data.JobAsync(id));
        }

        Assert.Equal(JobStage.Edit, (await data.JobAsync(busy))?.Stage);
        Assert.Equal(0, await data.Queue(db).EnqueueDeadlineBacklogAsync(30, s_since, s_start, Ct));
    }

    // A done document of the owner, received at the given time, as recognition leaves it.
    private static async Task<Guid> AddAsync(
        QueueDatabase data, DateTimeOffset receivedAt, Action<Document>? change = null, bool recognized = true, string text = "Zahlbar bis 15.12.2026",
        bool pages = true)
    {
        await using var db = data.Context();
        var document = Document.Receive("Scan 1", receivedAt, QueueDatabase.Owner, isPrivate: false);
        document.AttachFile(new DocumentFile(DocumentFileKind.Original, "Scan 1.jpg", "image/jpeg", 10, QueueDatabase.Sha256));
        document.StartProcessing();
        document.Complete(text);
        if (recognized)
        {
            document.Classify(new DocumentFields("Rechnung", null, null, null, null, null, []));
        }

        change?.Invoke(document);
        db.Documents.Add(document);
        await db.SaveChangesAsync(Ct);
        if (pages)
        {
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO document_pages (document_id, page, head, probably_blank, had_text_layer) VALUES ({document.Id}, 1, 'Zahlbar', false, false)", Ct);
        }

        return document.Id;
    }
}
