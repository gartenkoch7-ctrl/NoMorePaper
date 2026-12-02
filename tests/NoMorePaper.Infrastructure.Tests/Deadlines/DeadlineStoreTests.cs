using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Domain.Classification;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Infrastructure.Deadlines;
using NoMorePaper.Infrastructure.Tests.Accounts;
using NoMorePaper.Infrastructure.Tests.Classification;
using NoMorePaper.Infrastructure.Tests.Persistence;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Deadlines;

/// <summary>What an account reads of the deadlines against Postgres: only those of documents it sees, never the trash's.</summary>
[Collection(SharedPostgres.Name)]
public sealed class DeadlineStoreTests(PostgresFixture postgres)
{
    private static readonly DateOnly s_today = new(2026, 12, 2);
    private static readonly DateTimeOffset s_now = new(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnotherAccountsPrivateDocument_ShowsNoDeadline_InAnyRead()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "deadlines_private");
        var anna = Guid.CreateVersion7();
        var bob = Guid.CreateVersion7();
        var secret = await Seed.DocumentAsync(database.Db(), anna, isPrivate: true);
        var deadline = await AddAsync(database, secret.Id, DeadlineKind.Payment, s_today.AddDays(3));

        Assert.Single(await Store(database).ListVisibleAsync(anna, null, null, includeDone: false, Ct));
        Assert.Empty(await Store(database).ListVisibleAsync(bob, null, null, includeDone: true, Ct));
        Assert.Null(await Store(database).ForDocumentAsync(secret.Id, bob, Ct));
        Assert.Null(await Store(database).GetAsync(deadline.Id, bob, Ct));
        Assert.Null(await Store(database).FindDocumentIdAsync(deadline.Id, bob, Ct));
        Assert.Equal((0, 0), CountsOf(await Store(database).UpcomingAsync(bob, s_today, 14, 5, Ct)));
        Assert.Equal(secret.Id, await Store(database).FindDocumentIdAsync(deadline.Id, anna, Ct));
    }

    [Fact]
    public async Task ADocumentInTheTrash_ShowsNoDeadline_EvenToItsOwner()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "deadlines_trash");
        var anna = Guid.CreateVersion7();
        var db = database.Db();
        var document = await Seed.DocumentAsync(db, anna, isPrivate: false);
        var deadline = await AddAsync(database, document.Id, DeadlineKind.Payment, s_today.AddDays(1));
        document.MoveToTrash(anna, s_now);
        await db.SaveChangesAsync(Ct);

        Assert.Empty(await Store(database).ListVisibleAsync(anna, null, null, includeDone: true, Ct));
        Assert.Null(await Store(database).ForDocumentAsync(document.Id, anna, Ct));
        Assert.Null(await Store(database).FindDocumentIdAsync(deadline.Id, anna, Ct));
        Assert.Equal((0, 0), CountsOf(await Store(database).UpcomingAsync(anna, s_today, 14, 5, Ct)));
    }

    [Fact]
    public async Task AnEditor_CanEdit_UntilTheDocumentTurnsPrivate_ThenSeesNothing()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "deadlines_editor");
        var admin = await database.AddAdminAsync();
        var bob = await database.AddMemberAsync(admin.Id, "bob");
        var db = database.Db();
        var document = await Seed.DocumentAsync(db, admin.Id, isPrivate: false);
        document.SetEditors(admin.Id, [bob.Id]);
        await db.SaveChangesAsync(Ct);
        var deadline = await AddAsync(database, document.Id, DeadlineKind.Payment, s_today);

        var asEditor = await Store(database).GetAsync(deadline.Id, bob.Id, Ct);
        var asOwner = await Store(database).GetAsync(deadline.Id, admin.Id, Ct);
        var stranger = await database.AddMemberAsync(admin.Id, "carla");
        var asStranger = await Store(database).GetAsync(deadline.Id, stranger.Id, Ct);
        var turning = database.Db();
        (await turning.Documents.FindAsync([document.Id], Ct) ?? throw new InvalidOperationException("No document.")).MakePrivate(admin.Id);
        await turning.SaveChangesAsync(Ct);

        Assert.Equal((true, true, false), (asEditor?.CanEdit, asOwner?.CanEdit, asStranger?.CanEdit));
        Assert.Null(await Store(database).GetAsync(deadline.Id, bob.Id, Ct));
        Assert.Empty(await Store(database).ListVisibleAsync(bob.Id, null, null, includeDone: true, Ct));
        Assert.NotNull(await Store(database).GetAsync(deadline.Id, admin.Id, Ct));
    }

    [Fact]
    public async Task AView_CarriesTheTitleTheCorrespondentAndTheCalendarEntryOfTheAskingAccount()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "deadlines_view");
        var admin = await database.AddAdminAsync();
        var bob = await database.AddMemberAsync(admin.Id, "bob");
        var sender = await Seed.EntryAsync(database.Db(), ClassificationKind.Correspondent, "Stadtwerke", admin.Id);
        var shared = await Seed.DocumentAsync(database.Db(), admin.Id, isPrivate: false, Seed.Fields(correspondentId: sender));
        var plain = await Seed.DocumentAsync(database.Db(), admin.Id, isPrivate: false);
        var withSender = await AddAsync(database, shared.Id, DeadlineKind.Payment, s_today.AddDays(2));
        var without = await AddAsync(database, plain.Id, DeadlineKind.Other, s_today.AddDays(4));
        await AddCalendarEventAsync(database, admin.Id, withSender.Id);

        var forAdmin = await Store(database).ListVisibleAsync(admin.Id, null, null, includeDone: false, Ct);
        var forBob = await Store(database).ListVisibleAsync(bob.Id, null, null, includeDone: false, Ct);

        Assert.Equal([withSender.Id, without.Id], forAdmin.Select(view => view.Deadline.Id));
        Assert.Equal(("Brief", "Stadtwerke", true), (forAdmin[0].DocumentTitle, forAdmin[0].Correspondent, forAdmin[0].InCalendar));
        Assert.Equal((null, false), (forAdmin[1].Correspondent, forAdmin[1].InCalendar));
        Assert.Equal([false, false], forBob.Select(view => view.InCalendar));
    }

    [Fact]
    public async Task TheList_LeavesOutDoneAndDismissedUnlessAsked_AndFiltersByDay()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "deadlines_filter");
        var anna = Guid.CreateVersion7();
        var document = await Seed.DocumentAsync(database.Db(), anna, isPrivate: false);
        var open = await AddAsync(database, document.Id, DeadlineKind.Payment, s_today.AddDays(5));
        var done = await AddAsync(database, document.Id, DeadlineKind.Cancellation, s_today.AddDays(1));
        var dismissed = await AddAsync(database, document.Id, DeadlineKind.Other, s_today.AddDays(2));
        await ChangeAsync(database, done.Id, deadline => deadline.MarkDone(anna, s_now));
        await ChangeAsync(database, dismissed.Id, deadline => deadline.Dismiss(s_now));

        var openOnly = await Store(database).ListVisibleAsync(anna, null, null, includeDone: false, Ct);
        var withDone = await Store(database).ListVisibleAsync(anna, null, null, includeDone: true, Ct);
        var inRange = await Store(database).ListVisibleAsync(anna, s_today.AddDays(2), s_today.AddDays(5), includeDone: true, Ct);
        var forDocument = await Store(database).ForDocumentAsync(document.Id, anna, Ct);

        Assert.Equal([open.Id], openOnly.Select(view => view.Deadline.Id));
        Assert.Equal([done.Id, open.Id], withDone.Select(view => view.Deadline.Id));
        Assert.Equal([open.Id], inRange.Select(view => view.Deadline.Id));
        Assert.Equal(3, forDocument?.Count);
    }

    [Fact]
    public async Task Upcoming_TakesTheNextFourteenDays_AtMostFive_AndCountsTheOverdue()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "deadlines_upcoming");
        var anna = Guid.CreateVersion7();
        var document = await Seed.DocumentAsync(database.Db(), anna, isPrivate: false);
        foreach (var offset in new[] { 0, 1, 2, 3, 4, 5, 14, 15 })
        {
            await AddAsync(database, document.Id, DeadlineKind.Payment, s_today.AddDays(offset));
        }

        // Overdue: open, passed, and not an appointment or expiry (those are past, not overdue); a done one does not count.
        await AddAsync(database, document.Id, DeadlineKind.Payment, s_today.AddDays(-1));
        await AddAsync(database, document.Id, DeadlineKind.Cancellation, s_today.AddDays(-30));
        await AddAsync(database, document.Id, DeadlineKind.Appointment, s_today.AddDays(-2));
        await AddAsync(database, document.Id, DeadlineKind.Expiry, s_today.AddDays(-3));
        var finished = await AddAsync(database, document.Id, DeadlineKind.Payment, s_today.AddDays(-4));
        await ChangeAsync(database, finished.Id, deadline => deadline.MarkDone(anna, s_now));

        var upcoming = await Store(database).UpcomingAsync(anna, s_today, 14, 5, Ct);
        var wide = await Store(database).UpcomingAsync(anna, s_today, 14, 50, Ct);

        Assert.Equal(2, upcoming.Overdue);
        Assert.Equal(Enumerable.Range(0, 5).Select(s_today.AddDays), upcoming.Next.Select(view => view.Deadline.DueDate));
        Assert.Equal(7, wide.Next.Count);
        Assert.Equal(s_today.AddDays(14), wide.Next[^1].Deadline.DueDate);
    }

    private static (int Overdue, int Next) CountsOf(UpcomingDeadlines upcoming) =>
        (upcoming.Overdue, upcoming.Next.Count);

    private static EfDeadlineStore Store(AccountDatabase database) => new(database.Db());

    private static async Task<Deadline> AddAsync(AccountDatabase database, Guid documentId, DeadlineKind kind, DateOnly due)
    {
        var db = database.Db();
        var deadline = Deadline.Recognize(documentId, kind, due, null, "Frist", null, s_now);
        db.Deadlines.Add(deadline);
        await db.SaveChangesAsync();
        return deadline;
    }

    private static async Task ChangeAsync(AccountDatabase database, Guid id, Action<Deadline> change)
    {
        var db = database.Db();
        change(await db.Deadlines.FindAsync([id], Ct) ?? throw new InvalidOperationException("No deadline."));
        await db.SaveChangesAsync(Ct);
    }

    // The event has a foreign key to the account's calendar connection, which has to exist first.
    private static async Task AddCalendarEventAsync(AccountDatabase database, Guid accountId, Guid deadlineId)
    {
        var db = database.Db();
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO calendar_connections (account_id, calendar_url, status, secret, updated_at) VALUES ({accountId}, 'https://calendar.invalid/', 'Connected', decode('', 'hex'), now())",
            Ct);
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO calendar_events (account_id, deadline_id, href, content_hash, synced_at) VALUES ({accountId}, {deadlineId}, '/event.ics', repeat('0', 64), now())",
            Ct);
    }
}
