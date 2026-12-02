using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Processing;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Infrastructure.Tests.Processing;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Deadlines;

/// <summary>Documents waiting at the deadline stage and their deadlines, for the queue tests.</summary>
internal static class DeadlineQueueData
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static DocumentFields Fields => new("Stromrechnung", null, null, new DateOnly(2026, 11, 1), null, null, []);

    /// <summary>A document whose recognition is done: its job waits at the deadline stage.</summary>
    public static async Task<Guid> DeadlineJobAsync(QueueDatabase data, DocumentFields? fields = null)
    {
        var id = await data.AddRecognitionJobAsync(QueueDatabase.Start);
        await using var db = data.Context();
        var queue = data.Queue(db);
        var claim = (await queue.ClaimNextAsync(QueueDatabase.LockFor, Ct))!;
        await queue.CompleteRecognitionAsync(claim, fields ?? Fields, wasPrivate: false, QueueDatabase.Owner, Ct);
        Assert.Equal(JobStage.Deadlines, (await data.JobAsync(id))?.Stage);
        return id;
    }

    public static Deadline Found(Guid documentId, DeadlineKind kind, DateOnly due, TimeOnly? time = null) =>
        Deadline.Recognize(documentId, kind, due, time, null, null, QueueDatabase.Start);

    public static async Task AddAsync(QueueDatabase data, params Deadline[] deadlines)
    {
        await using var db = data.Context();
        db.Deadlines.AddRange(deadlines);
        await db.SaveChangesAsync(Ct);
    }

    public static async Task<List<Deadline>> DeadlinesAsync(QueueDatabase data, Guid id)
    {
        await using var db = data.Context();
        return await db.Deadlines.AsNoTracking().Where(deadline => deadline.DocumentId == id).ToListAsync(Ct);
    }
}
