using NoMorePaper.Application.Calendar;
using NoMorePaper.Domain.Classification;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Infrastructure.Calendar;
using NoMorePaper.Infrastructure.Tests.Accounts;
using NoMorePaper.Infrastructure.Tests.Classification;
using NoMorePaper.Infrastructure.Tests.Persistence;
using Xunit;

namespace NoMorePaper.Infrastructure.Tests.Calendar;

/// <summary>The calendar store against Postgres: what the sync should write, and connections and events as stored.</summary>
[Collection(SharedPostgres.Name)]
public sealed class CalendarStoreTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 14, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly s_due = new(2026, 12, 20);
    private static readonly Uri s_calendar = new("https://p01-caldav.icloud.com/1/calendars/nomorepaper/");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Candidates_AreTheOpenDeadlinesOfDocumentsTheAccountSees_NeverOfTheTrash()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "calendar_candidates");
        var anna = await database.AddAdminAsync();
        var bob = await database.AddMemberAsync(anna.Id, "bob");
        var sender = await Seed.EntryAsync(database.Db(), ClassificationKind.Correspondent, "Stadtwerke", anna.Id);
        var shared = await Seed.DocumentAsync(database.Db(), anna.Id, isPrivate: false, Seed.Fields(correspondentId: sender));
        var annasPrivate = await Seed.DocumentAsync(database.Db(), anna.Id, isPrivate: true);
        var trashed = await Seed.DocumentAsync(database.Db(), anna.Id, isPrivate: false);
        var onShared = await AddAsync(database, shared.Id, DeadlineKind.Payment);
        var onPrivate = await AddAsync(database, annasPrivate.Id, DeadlineKind.Cancellation);
        var onTrashed = await AddAsync(database, trashed.Id, DeadlineKind.Other);
        var done = await AddAsync(database, shared.Id, DeadlineKind.Objection);
        var db = database.Db();
        (await db.Deadlines.FindAsync([done.Id], Ct))!.MarkDone(anna.Id, s_now);
        (await db.Documents.FindAsync([trashed.Id], Ct))!.MoveToTrash(anna.Id, s_now);
        await db.SaveChangesAsync(Ct);

        var forAnna = await Store(database).CandidatesAsync(anna.Id, Ct);
        var forBob = await Store(database).CandidatesAsync(bob.Id, Ct);

        Assert.Equal(new[] { onShared.Id, onPrivate.Id }.Order(), forAnna.Select(candidate => candidate.Deadline.Id).Order());
        Assert.Equal("Stadtwerke", forAnna.Single(candidate => candidate.Deadline.Id == onShared.Id).Correspondent);
        Assert.Equal([onShared.Id], forBob.Select(candidate => candidate.Deadline.Id));
        Assert.DoesNotContain(forAnna, candidate => candidate.Deadline.Id == onTrashed.Id);
    }

    [Fact]
    public async Task AConnection_IsStoredAndRecorded_AndReconnectingTheSameCalendarKeepsItsEvents()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "calendar_connection");
        var anna = await database.AddAdminAsync();
        var store = Store(database);
        var deadlineId = Guid.CreateVersion7();

        await store.ConnectAsync(anna.Id, s_calendar, [1, 2, 3], s_now, Ct);
        var basis = (await store.GetAsync(anna.Id, Ct))!;
        Assert.True(await store.SaveEventAsync(basis, Event(deadlineId, "\"v1\""), s_now, Ct));
        Assert.True(await store.SaveEventAsync(basis, Event(deadlineId, null), s_now, Ct));
        Assert.True(await store.RecordAsync(basis, CalendarSyncRecord.Success(s_now.AddMinutes(1), full: true), Ct));
        Assert.True(await store.RecordAsync(basis, CalendarSyncRecord.Failure(CalendarSyncStatus.Throttled, "throttled", s_now.AddMinutes(6)), Ct));

        var connection = (await Store(database).GetAsync(anna.Id, Ct))!;
        Assert.Equal((s_calendar, CalendarSyncStatus.Throttled, "throttled"), (connection.Calendar, connection.Status, connection.Problem));
        Assert.Equal((s_now.AddMinutes(1), s_now.AddMinutes(1), s_now.AddMinutes(6)), (connection.LastSyncAt, connection.LastFullSyncAt, connection.UpdatedAt));
        Assert.Equal([1, 2, 3], connection.Secret);
        Assert.Equal([anna.Id], await Store(database).ConnectedAccountsAsync(Ct));
        var stored = Assert.Single(await Store(database).EventsAsync(anna.Id, Ct));
        Assert.Equal((deadlineId, (string?)null, new string('a', 64)), (stored.DeadlineId, stored.ETag, stored.ContentHash));

        await Store(database).ConnectAsync(anna.Id, s_calendar, [4], s_now.AddHours(1), Ct);
        var again = (await Store(database).GetAsync(anna.Id, Ct))!;
        Assert.Equal((CalendarSyncStatus.Ok, (string?)null, s_now.AddMinutes(1)), (again.Status, again.Problem, again.LastSyncAt));
        Assert.Equal([4], again.Secret);
        Assert.True(await Store(database).SaveEventAsync(again, Event(Guid.CreateVersion7(), null) with { ContentHash = CalendarEventHash.Pending }, s_now, Ct));
        Assert.Equal(1, await Store(database).CountEventsAsync(anna.Id, Ct));

        // A run that read the connection before the new password: its outcome does not count, its events do.
        Assert.False(await Store(database).RecordAsync(basis, CalendarSyncRecord.Failure(CalendarSyncStatus.AuthFailed, "auth", s_now.AddHours(2)), Ct));
        Assert.False(await Store(database).MoveCalendarAsync(basis, new Uri(s_calendar, "../moved/"), keepEvents: false, s_now.AddHours(2), Ct));
        Assert.True(await Store(database).SaveEventAsync(basis, Event(Guid.CreateVersion7(), null), s_now, Ct));
        Assert.Equal((CalendarSyncStatus.Ok, s_calendar), ((await Store(database).GetAsync(anna.Id, Ct))!.Status, (await Store(database).GetAsync(anna.Id, Ct))!.Calendar));
    }

    [Fact]
    public async Task AnotherCalendar_ForgetsTheEvents_AndADisconnectRemovesEverything()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "calendar_other");
        var anna = await database.AddAdminAsync();
        var bob = await database.AddMemberAsync(anna.Id, "bob");
        await Store(database).ConnectAsync(anna.Id, s_calendar, [1], s_now, Ct);
        await Store(database).ConnectAsync(bob.Id, s_calendar, [1], s_now, Ct);
        var first = (await Store(database).GetAsync(anna.Id, Ct))!;
        await Store(database).SaveEventAsync(first, Event(Guid.CreateVersion7(), "\"v1\""), s_now, Ct);
        await Store(database).SaveEventAsync((await Store(database).GetAsync(bob.Id, Ct))!, Event(Guid.CreateVersion7(), "\"v1\""), s_now, Ct);
        await Store(database).RecordAsync(first, CalendarSyncRecord.Success(s_now, full: true), Ct);

        var other = new Uri("https://p01-caldav.icloud.com/1/calendars/other/");
        await Store(database).ConnectAsync(anna.Id, other, [2], s_now.AddHours(1), Ct);
        var connection = (await Store(database).GetAsync(anna.Id, Ct))!;
        Assert.Equal((other, (DateTimeOffset?)null, (DateTimeOffset?)null), (connection.Calendar, connection.LastSyncAt, connection.LastFullSyncAt));
        Assert.Equal(0, await Store(database).CountEventsAsync(anna.Id, Ct));
        Assert.False(await Store(database).SaveEventAsync(first, Event(Guid.CreateVersion7(), "\"v1\""), s_now, Ct));

        // The same calendar on another host keeps its events, at their addresses there.
        var kept = Guid.CreateVersion7();
        var redirected = Guid.CreateVersion7();
        await Store(database).SaveEventAsync(connection, new(kept, new Uri(other, $"{kept:D}.ics"), "\"v1\"", new string('a', 64)), s_now, Ct);
        await Store(database).SaveEventAsync(
            connection, new(redirected, new Uri($"https://p43-caldav.icloud.com{other.AbsolutePath}{redirected:D}.ics"), "\"v1\"", new string('a', 64)), s_now, Ct);
        var otherHost = new Uri("https://p45-caldav.icloud.com" + other.AbsolutePath);
        Assert.True(await Store(database).MoveCalendarAsync(connection, otherHost, keepEvents: true, s_now.AddHours(2), Ct));
        var moved = (await Store(database).GetAsync(anna.Id, Ct))!;
        Assert.Equal((otherHost, (DateTimeOffset?)null), (moved.Calendar, moved.LastFullSyncAt));
        var hrefs = (await Store(database).EventsAsync(anna.Id, Ct)).Select(stored => stored.Href.AbsoluteUri).Order(StringComparer.Ordinal);
        Assert.Equal(new[] { kept, redirected }.Select(id => new Uri(otherHost, $"{id:D}.ics").AbsoluteUri).Order(StringComparer.Ordinal), hrefs);

        // So does a reconnect that finds it on yet another host.
        var thirdHost = new Uri("https://p46-caldav.icloud.com" + other.AbsolutePath);
        await Store(database).ConnectAsync(anna.Id, thirdHost, [3], s_now.AddHours(2), Ct);
        moved = (await Store(database).GetAsync(anna.Id, Ct))!;
        Assert.All(await Store(database).EventsAsync(anna.Id, Ct), stored => Assert.Equal(thirdHost.Host, stored.Href.Host));
        Assert.Equal(2, await Store(database).CountEventsAsync(anna.Id, Ct));

        Assert.True(await Store(database).MoveCalendarAsync(moved, s_calendar, keepEvents: false, s_now.AddHours(2), Ct));
        Assert.Equal(0, await Store(database).CountEventsAsync(anna.Id, Ct));
        Assert.Equal(s_calendar, (await Store(database).GetAsync(anna.Id, Ct))!.Calendar);

        Assert.True(await Store(database).DisconnectAsync(anna.Id, Ct));
        Assert.False(await Store(database).DisconnectAsync(anna.Id, Ct));
        Assert.Null(await Store(database).GetAsync(anna.Id, Ct));
        Assert.False(await Store(database).SaveEventAsync(connection with { Calendar = s_calendar }, Event(Guid.CreateVersion7(), null), s_now, Ct));
        Assert.Equal(0, await Store(database).CountEventsAsync(anna.Id, Ct));
        Assert.Equal(1, await Store(database).CountEventsAsync(bob.Id, Ct));
    }

    [Fact]
    public async Task DisconnectIfOnly_RemovesTheConnection_OnlyWhileNoOtherEventIsRemembered()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "calendar_disconnect_if");
        var anna = await database.AddAdminAsync();
        await Store(database).ConnectAsync(anna.Id, s_calendar, [1], s_now, Ct);
        var basis = (await Store(database).GetAsync(anna.Id, Ct))!;
        var refused = Event(Guid.CreateVersion7(), "\"v1\"");
        var written = Event(Guid.CreateVersion7(), "\"v1\"");
        await Store(database).SaveEventAsync(basis, refused, s_now, Ct);
        await Store(database).SaveEventAsync(basis, written, s_now, Ct);

        Assert.Equal([written], await Store(database).DisconnectIfOnlyAsync(basis, [refused], anyway: false, Ct));
        Assert.Equal([written], await Store(database).DisconnectIfOnlyAsync(basis, [refused, written with { ETag = "\"v2\"" }], anyway: false, Ct));
        Assert.Null(await Store(database).DisconnectIfOnlyAsync(basis with { Secret = [9] }, [refused, written], anyway: true, Ct));
        Assert.NotNull(await Store(database).GetAsync(anna.Id, Ct));

        // Forgetting a taken-out event leaves a newer version a sync remembered meanwhile.
        Assert.False(await Store(database).ForgetEventAsync(anna.Id, written with { ETag = "\"v0\"" }, Ct));
        Assert.Equal(2, (await Store(database).EventsAsync(anna.Id, Ct)).Count);
        Assert.True(await Store(database).ForgetEventAsync(anna.Id, written, Ct));
        Assert.Equal([refused], await Store(database).EventsAsync(anna.Id, Ct));

        var disconnected = await Store(database).DisconnectIfOnlyAsync(basis, [refused], anyway: false, Ct);
        Assert.NotNull(disconnected);
        Assert.Empty(disconnected);
        Assert.Null(await Store(database).GetAsync(anna.Id, Ct));
        Assert.Empty(await Store(database).EventsAsync(anna.Id, Ct));
        Assert.Null(await Store(database).DisconnectIfOnlyAsync(basis, [refused], anyway: false, Ct));

        // Anyway: what a sync remembered meanwhile goes with the connection, and is said.
        await Store(database).ConnectAsync(anna.Id, s_calendar, [2], s_now, Ct);
        var again = (await Store(database).GetAsync(anna.Id, Ct))!;
        await Store(database).SaveEventAsync(again, written, s_now, Ct);
        Assert.Equal([written], await Store(database).DisconnectIfOnlyAsync(again, [], anyway: true, Ct));
        Assert.Null(await Store(database).GetAsync(anna.Id, Ct));
    }

    [Fact]
    public async Task AnEventRememberedBeforeItIsWritten_DoesNotCountAsInTheCalendar()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "calendar_pending");
        var anna = await database.AddAdminAsync();
        var document = await Seed.DocumentAsync(database.Db(), anna.Id, isPrivate: false);
        var deadline = await AddAsync(database, document.Id, DeadlineKind.Payment);
        await Store(database).ConnectAsync(anna.Id, s_calendar, [1], s_now, Ct);
        var basis = (await Store(database).GetAsync(anna.Id, Ct))!;
        var deadlines = new Infrastructure.Deadlines.EfDeadlineStore(database.Db());

        await Store(database).SaveEventAsync(basis, Event(deadline.Id, null) with { ContentHash = CalendarEventHash.Pending }, s_now, Ct);
        Assert.False(Assert.Single(await deadlines.ListVisibleAsync(anna.Id, null, null, includeDone: false, Ct)).InCalendar);

        await Store(database).SaveEventAsync(basis, Event(deadline.Id, "\"v1\""), s_now, Ct);
        Assert.True(Assert.Single(await deadlines.ListVisibleAsync(anna.Id, null, null, includeDone: false, Ct)).InCalendar);
    }

    [Fact]
    public async Task KindSettings_AreTheAccountsOwn()
    {
        await using var database = await AccountDatabase.CreateAsync(postgres, "calendar_kinds");
        var anna = await database.AddAdminAsync();
        var bob = await database.AddMemberAsync(anna.Id, "bob");
        var setting = new DeadlineKindSetting(DeadlineKind.Payment, DeadlineAdoption.Automatic, 5);
        Assert.NotEqual(DeadlineDefaults.For(DeadlineKind.Payment), setting);
        Assert.True(await new Infrastructure.Deadlines.EfDeadlineStore(database.Db()).SetSettingsAsync(anna.Id, [setting], Ct));

        Assert.Equal([setting], await Store(database).KindSettingsAsync(anna.Id, Ct));
        Assert.Empty(await Store(database).KindSettingsAsync(bob.Id, Ct));
    }

    private static EfCalendarStore Store(AccountDatabase database) => new(database.Db());

    private static SyncedCalendarEvent Event(Guid deadlineId, string? etag) =>
        new(deadlineId, new Uri(s_calendar, $"{deadlineId:D}.ics"), etag, new string('a', 64));

    private static async Task<Deadline> AddAsync(AccountDatabase database, Guid documentId, DeadlineKind kind)
    {
        var db = database.Db();
        var deadline = Deadline.CreateManual(documentId, kind, s_due, null, "Frist", s_now);
        db.Deadlines.Add(deadline);
        await db.SaveChangesAsync(Ct);
        return deadline;
    }
}
