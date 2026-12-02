using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Infrastructure.Persistence;
using NoMorePaper.Server.Tests.Hosting;

namespace NoMorePaper.Server.Tests.Deadlines;

/// <summary>Plays the Worker's part in the database: deadlines recognized in a document.</summary>
internal static class DeadlineSeed
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    /// <returns>The id of a deadline of the document, recognized by the model and not yet confirmed.</returns>
    public static async Task<Guid> RecognizeAsync(
        this ApiFixture api, Guid documentId, DeadlineKind kind, DateOnly due, string? what = "Rechnung zahlen")
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var deadline = Deadline.Recognize(documentId, kind, due, null, what, null, DateTimeOffset.UtcNow);
        db.Deadlines.Add(deadline);
        await db.SaveChangesAsync();
        return deadline.Id;
    }
}
