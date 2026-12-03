using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Calendar;
using NoMorePaper.Application.Links;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Tests.Calendar;

/// <summary>
/// The sync with a calendar and a store in memory and a clock the test moves; "today" is the UTC day of the clock.
/// Deadlines are added as candidates of an account, as the store would find them.
/// </summary>
internal sealed class CalendarHarness
{
    public static readonly DateTimeOffset Start = new(2026, 12, 14, 8, 0, 0, TimeSpan.Zero);

    public static readonly DateOnly Today = DateOnly.FromDateTime(Start.UtcDateTime);

    public static readonly CalendarCredentials Credentials = new("anna@example.com", "abcd-efgh-ijkl-mnop");

    public CalendarHarness()
    {
        Sync = new SyncCalendar(Store, Client, new CalendarSecrets(Secrets), new Links(), Clock, Log);
        All = new SyncAllCalendars(Store, Sync, Clock, AllLog);
    }

    public FakeCalendarStore Store { get; } = new();

    public FakeCalendarClient Client { get; } = new();

    public PlainSecrets Secrets { get; } = new();

    public MovableClock Clock { get; } = new(Start);

    public RecordingLogger<SyncCalendar> Log { get; } = new();

    public RecordingLogger<SyncAllCalendars> AllLog { get; } = new();

    public SyncCalendar Sync { get; }

    public SyncAllCalendars All { get; }

    public static Uri LinkOf(Guid documentId) => new($"https://nomorepaper.example.ts.net/dokumente/{documentId:D}");

    public Guid Connect(Guid? accountId = null)
    {
        var id = accountId ?? Guid.CreateVersion7();
        Store.ConnectAsync(id, FakeCalendarClient.Home, new CalendarSecrets(Secrets).Protect(Credentials), Clock.GetUtcNow(), CancellationToken.None)
            .GetAwaiter().GetResult();
        return id;
    }

    /// <summary>A deadline added by hand (counts as confirmed) to a document the account sees.</summary>
    public Deadline Manual(Guid accountId, DeadlineKind kind, DateOnly due, string? correspondent = null, TimeOnly? time = null)
    {
        var deadline = Deadline.CreateManual(Guid.CreateVersion7(), kind, due, time, "Frist", Clock.GetUtcNow());
        See(accountId, deadline, correspondent);
        return deadline;
    }

    /// <summary>A deadline the local LLM found; nobody confirmed it.</summary>
    public Deadline Recognized(Guid accountId, DeadlineKind kind, DateOnly due)
    {
        var deadline = Deadline.Recognize(Guid.CreateVersion7(), kind, due, null, "Frist", null, Clock.GetUtcNow());
        See(accountId, deadline, null);
        return deadline;
    }

    public void See(Guid accountId, Deadline deadline, string? correspondent = null)
    {
        if (!Store.Candidates.TryGetValue(accountId, out var list))
        {
            Store.Candidates[accountId] = list = [];
        }

        list.Add(new CalendarCandidate(deadline, correspondent));
    }

    public void Hide(Guid accountId, Deadline deadline) => Store.Candidates[accountId].RemoveAll(candidate => candidate.Deadline.Id == deadline.Id);

    public void Set(Guid accountId, DeadlineKind kind, DeadlineAdoption adoption, int leadDays) =>
        Store.Settings[accountId] = [new DeadlineKindSetting(kind, adoption, leadDays)];

    public Task<CalendarSyncOutcome> RunAsync(Guid accountId) => Sync.SyncAsync(accountId, CancellationToken.None);

    /// <summary>Calls of the client since the last <see cref="Take"/>.</summary>
    public List<string> Take()
    {
        var calls = Client.Calls.ToList();
        Client.Calls.Clear();
        return calls;
    }

    public CalendarConnection Connection(Guid accountId) => Store.Connections[accountId];

    /// <summary>Disconnecting with this calendar and store while <paramref name="current"/> is signed in.</summary>
    public DisconnectCalendar Disconnect(ICurrentAccount current, ILogger<DisconnectCalendar>? log = null) =>
        new(Client, Store, new CalendarSecrets(Secrets), current, log ?? NullLogger<DisconnectCalendar>.Instance);

    /// <summary>A clock the test moves; its local time zone is UTC.</summary>
    internal sealed class MovableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Links : IAppLinks
    {
        public Uri? Document(Guid id) => LinkOf(id);
    }
}
