using NoMorePaper.Application.Calendar;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Tests.Calendar;

/// <summary>Connections, written events and the candidates per account in memory, as <c>EfCalendarStore</c> keeps them.</summary>
internal sealed class FakeCalendarStore : ICalendarStore
{
    public Dictionary<Guid, CalendarConnection> Connections { get; } = [];

    public Dictionary<(Guid Account, Guid Deadline), SyncedCalendarEvent> Events { get; } = [];

    /// <summary>What <see cref="CandidatesAsync"/> answers per account: the deadlines of the documents it sees.</summary>
    public Dictionary<Guid, List<CalendarCandidate>> Candidates { get; } = [];

    public Dictionary<Guid, List<DeadlineKindSetting>> Settings { get; } = [];

    /// <summary>Accounts whose connection cannot be read (the database fails).</summary>
    public HashSet<Guid> Broken { get; } = [];

    /// <summary>Runs before an event is remembered, e.g. to disconnect meanwhile.</summary>
    public Action? BeforeSaveEvent { get; set; }

    /// <summary>Runs before the remembered events are read, e.g. to let the database fail.</summary>
    public Action? BeforeEvents { get; set; }

    /// <summary>Runs before a taken-out event is forgotten, e.g. to let a sync write it again meanwhile.</summary>
    public Action? BeforeForget { get; set; }

    public Task<IReadOnlyList<Guid>> ConnectedAccountsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Guid>>([.. Connections.Keys.Concat(Broken).Distinct().Order()]);

    public Task<CalendarConnection?> GetAsync(Guid accountId, CancellationToken cancellationToken) =>
        Broken.Contains(accountId)
            ? throw new InvalidOperationException("Database down.")
            : Task.FromResult(Connections.GetValueOrDefault(accountId));

    public Task ConnectAsync(Guid accountId, Uri calendar, byte[] secret, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var before = Connections.GetValueOrDefault(accountId);
        var same = before?.Calendar == calendar;
        if (before?.Calendar.AbsolutePath != calendar.AbsolutePath)
        {
            ForgetEvents(accountId);
        }

        MoveEvents(accountId, calendar);

        Connections[accountId] = new CalendarConnection(
            accountId, calendar, CalendarSyncStatus.Ok, null, same ? before!.LastSyncAt : null, same ? before!.LastFullSyncAt : null, secret, at);
        return Task.CompletedTask;
    }

    public Task<bool> RecordAsync(CalendarConnection basis, CalendarSyncRecord record, CancellationToken cancellationToken)
    {
        if (!Unchanged(basis, out var connection))
        {
            return Task.FromResult(false);
        }

        Connections[basis.AccountId] = connection with
        {
            Status = record.Status,
            Problem = record.Problem,
            LastSyncAt = record.SyncedAt ?? connection.LastSyncAt,
            LastFullSyncAt = record.FullSyncAt ?? connection.LastFullSyncAt,
            UpdatedAt = record.At,
        };
        return Task.FromResult(true);
    }

    public Task<bool> MoveCalendarAsync(CalendarConnection basis, Uri calendar, bool keepEvents, DateTimeOffset at, CancellationToken cancellationToken)
    {
        if (!Unchanged(basis, out var connection))
        {
            return Task.FromResult(false);
        }

        if (keepEvents)
        {
            MoveEvents(basis.AccountId, calendar);
        }
        else
        {
            ForgetEvents(basis.AccountId);
        }

        Connections[basis.AccountId] = connection with { Calendar = calendar, LastFullSyncAt = null, UpdatedAt = at };
        return Task.FromResult(true);
    }

    public Task<bool> DisconnectAsync(Guid accountId, CancellationToken cancellationToken)
    {
        ForgetEvents(accountId);
        return Task.FromResult(Connections.Remove(accountId));
    }

    public async Task<IReadOnlyList<SyncedCalendarEvent>?> DisconnectIfOnlyAsync(
        CalendarConnection basis, IReadOnlyCollection<SyncedCalendarEvent> remaining, bool anyway, CancellationToken cancellationToken)
    {
        if (!Connections.TryGetValue(basis.AccountId, out var connection) || !connection.Secret.SequenceEqual(basis.Secret))
        {
            return null;
        }

        var others = (await EventsAsync(basis.AccountId, cancellationToken)).Where(calendarEvent => !remaining.Contains(calendarEvent)).ToList();
        if (others.Count == 0 || anyway)
        {
            await DisconnectAsync(basis.AccountId, cancellationToken);
        }

        return others;
    }

    public Task<IReadOnlyList<SyncedCalendarEvent>> EventsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        BeforeEvents?.Invoke();
        return Task.FromResult<IReadOnlyList<SyncedCalendarEvent>>([.. Events.Where(entry => entry.Key.Account == accountId).Select(entry => entry.Value)]);
    }

    public Task<int> CountEventsAsync(Guid accountId, CancellationToken cancellationToken) =>
        Broken.Contains(accountId)
            ? throw new InvalidOperationException("Database down.")
            : Task.FromResult(Events.Count(entry => entry.Key.Account == accountId && entry.Value.ContentHash != CalendarEventHash.Pending));

    public Task<bool> SaveEventAsync(CalendarConnection basis, SyncedCalendarEvent calendarEvent, DateTimeOffset at, CancellationToken cancellationToken)
    {
        BeforeSaveEvent?.Invoke();
        if (Connections.GetValueOrDefault(basis.AccountId)?.Calendar != basis.Calendar)
        {
            return Task.FromResult(false);
        }

        Events[(basis.AccountId, calendarEvent.DeadlineId)] = calendarEvent;
        return Task.FromResult(true);
    }

    public Task RemoveEventAsync(Guid accountId, Guid deadlineId, CancellationToken cancellationToken)
    {
        Events.Remove((accountId, deadlineId));
        return Task.CompletedTask;
    }

    public Task<bool> ForgetEventAsync(Guid accountId, SyncedCalendarEvent calendarEvent, CancellationToken cancellationToken)
    {
        BeforeForget?.Invoke();
        var same = Events.TryGetValue((accountId, calendarEvent.DeadlineId), out var stored)
            && (stored.ETag, stored.ContentHash) == (calendarEvent.ETag, calendarEvent.ContentHash);
        return Task.FromResult(same && Events.Remove((accountId, calendarEvent.DeadlineId)));
    }

    public Task<IReadOnlyList<CalendarCandidate>> CandidatesAsync(Guid accountId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CalendarCandidate>>([.. Candidates.GetValueOrDefault(accountId) ?? []]);

    public Task<IReadOnlyList<DeadlineKindSetting>> KindSettingsAsync(Guid accountId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<DeadlineKindSetting>>([.. Settings.GetValueOrDefault(accountId) ?? []]);

    private bool Unchanged(CalendarConnection basis, out CalendarConnection connection)
    {
        connection = Connections.GetValueOrDefault(basis.AccountId)!;
        return connection is not null && connection.Calendar == basis.Calendar && connection.Secret.SequenceEqual(basis.Secret);
    }

    private void MoveEvents(Guid accountId, Uri calendar)
    {
        foreach (var (key, calendarEvent) in Events.Where(entry => entry.Key.Account == accountId).ToList())
        {
            Events[key] = calendarEvent with { Href = new Uri(calendar, calendarEvent.Href.PathAndQuery) };
        }
    }

    private void ForgetEvents(Guid accountId)
    {
        foreach (var key in Events.Keys.Where(key => key.Account == accountId).ToList())
        {
            Events.Remove(key);
        }
    }
}
