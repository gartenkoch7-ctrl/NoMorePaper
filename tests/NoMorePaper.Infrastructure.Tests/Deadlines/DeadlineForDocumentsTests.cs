using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Infrastructure.Deadlines;
using NoMorePaper.Infrastructure.Tests.Accounts;
using NoMorePaper.Infrastructure.Tests.Classification;
using NoMorePaper.Infrastructure.Tests.Persistence;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Deadlines;

/// <summary>The deadlines of several documents in one read (the contract's cancellation deadline): the same visibility as every other read.</summary>
[Collection(SharedPostgres.Name)]
public sealed class DeadlineForDocumentsTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ForDocuments_ReadsTheDeadlinesOfVisibleDocuments_NotPrivateForeignOnesNorTheTrash_AndNothingForNoIds()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "deadlines_for_documents");
        var anna = Guid.CreateVersion7();
        var bob = Guid.CreateVersion7();
        var db = database.Db();
        var shared = await Seed.DocumentAsync(db, anna, isPrivate: false);
        var secret = await Seed.DocumentAsync(db, anna, isPrivate: true);
        var trashed = await Seed.DocumentAsync(db, anna, isPrivate: false);
        trashed.MoveToTrash(anna, s_now);
        foreach (var document in new[] { shared, secret, trashed })
        {
            db.Deadlines.Add(Deadline.Recognize(document.Id, DeadlineKind.Payment, new DateOnly(2026, 12, 20), null, "Frist", null, s_now));
        }

        await db.SaveChangesAsync(Ct);
        var ids = new[] { shared.Id, secret.Id, trashed.Id };
        var store = new EfDeadlineStore(database.Db());

        Assert.Equal(
            new HashSet<Guid> { shared.Id, secret.Id },
            (await store.ForDocumentsAsync(ids, anna, Ct)).Select(view => view.Deadline.DocumentId).ToHashSet());
        Assert.Equal([shared.Id], (await store.ForDocumentsAsync(ids, bob, Ct)).Select(view => view.Deadline.DocumentId));
        Assert.Empty(await store.ForDocumentsAsync([], anna, Ct));
    }
}
