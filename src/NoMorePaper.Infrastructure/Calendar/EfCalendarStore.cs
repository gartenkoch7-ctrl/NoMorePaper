using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Calendar;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Infrastructure.Deadlines;
using NoMorePaper.Infrastructure.Persistence;

namespace NoMorePaper.Infrastructure.Calendar;

/// <summary>
/// The calendar connections and written events in Postgres, and what the sync should write. Reads of documents
/// are EF queries, so the query filter leaves out the trash (<see cref="TrashSql.FilterName"/>); the privacy rule
/// is the one of <see cref="Document.IsVisibleTo"/>. Nothing is tracked: every change is one statement.
/// </summary>
public sealed partial class EfCalendarStore(AppDbContext db) : ICalendarStore
{
    public async Task<IReadOnlyList<Guid>> ConnectedAccountsAsync(CancellationToken cancellationToken) =>
        await Connections().OrderBy(row => row.AccountId).Select(row => row.AccountId).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<CalendarConnection?> GetAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var row = await Connections().FirstOrDefaultAsync(row => row.AccountId == accountId, cancellationToken).ConfigureAwait(false);
        return row is null
            ? null
            : new CalendarConnection(
                row.AccountId,
                new Uri(row.CalendarUrl),
                Enum.TryParse<CalendarSyncStatus>(row.Status, out var status) ? status : CalendarSyncStatus.Failing,
                row.Problem,
                row.LastSyncAt,
                row.LastFullSyncAt,
                row.Secret,
                row.UpdatedAt);
    }

    public async Task<bool> RecordAsync(CalendarConnection basis, CalendarSyncRecord record, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(basis);
        ArgumentNullException.ThrowIfNull(record);
        var status = record.Status.ToString();
        var syncedAt = record.SyncedAt?.ToUniversalTime();
        var fullSyncAt = record.FullSyncAt?.ToUniversalTime();
        var at = record.At.ToUniversalTime();
        return await Unchanged(basis)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.Status, status)
                    .SetProperty(row => row.Problem, record.Problem)
                    .SetProperty(row => row.LastSyncAt, row => syncedAt ?? row.LastSyncAt)
                    .SetProperty(row => row.LastFullSyncAt, row => fullSyncAt ?? row.LastFullSyncAt)
                    .SetProperty(row => row.UpdatedAt, at),
                cancellationToken)
            .ConfigureAwait(false) > 0;
    }

    public async Task<bool> DisconnectAsync(Guid accountId, CancellationToken cancellationToken) =>
        await Connections().Where(row => row.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;

    public async Task<IReadOnlyList<SyncedCalendarEvent>> EventsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var rows = await Events().Where(row => row.AccountId == accountId).OrderBy(row => row.DeadlineId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. rows.Select(row => new SyncedCalendarEvent(row.DeadlineId, new Uri(row.Href), row.ETag, row.ContentHash))];
    }

    // A pending event may never have been written.
    public Task<int> CountEventsAsync(Guid accountId, CancellationToken cancellationToken) =>
        Events().CountAsync(row => row.AccountId == accountId && row.ContentHash != CalendarEventHash.Pending, cancellationToken);

    public Task RemoveEventAsync(Guid accountId, Guid deadlineId, CancellationToken cancellationToken) =>
        Events().Where(row => row.AccountId == accountId && row.DeadlineId == deadlineId).ExecuteDeleteAsync(cancellationToken);

    public async Task<bool> ForgetEventAsync(Guid accountId, SyncedCalendarEvent calendarEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(calendarEvent);
        // Version and content tell a rewrite apart (every write gets a new ETag); the address may be spelled
        // differently after a host move, so it is not compared.
        var (deadlineId, etag, hash) = (calendarEvent.DeadlineId, calendarEvent.ETag, calendarEvent.ContentHash);
        return await Events()
            .Where(row => row.AccountId == accountId && row.DeadlineId == deadlineId && row.ETag == etag && row.ContentHash == hash)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    public async Task<IReadOnlyList<CalendarCandidate>> CandidatesAsync(Guid accountId, CancellationToken cancellationToken)
    {
        // Shared documents and the account's own private ones; a document without owner (M1) is never private.
        var rows = await (
                from deadline in db.Deadlines.AsNoTracking()
                join document in db.Documents.AsNoTracking() on deadline.DocumentId equals document.Id
                where deadline.State == DeadlineState.Open && (!document.IsPrivate || document.OwnerId == accountId)
                orderby deadline.DueDate, deadline.Id
                select new
                {
                    Deadline = deadline,
                    Correspondent = db.Correspondents
                        .Where(correspondent => correspondent.Id == document.CorrespondentId)
                        .Select(correspondent => correspondent.Name)
                        .FirstOrDefault(),
                })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return [.. rows.Select(row => new CalendarCandidate(row.Deadline, row.Correspondent))];
    }

    public async Task<IReadOnlyList<DeadlineKindSetting>> KindSettingsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<DeadlineKindSettingRow>().AsNoTracking()
            .Where(row => row.AccountId == accountId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return [.. rows.Select(row => new DeadlineKindSetting(row.Kind, row.Adoption, row.LeadDays))];
    }

    private IQueryable<CalendarConnectionRow> Connections() => db.Set<CalendarConnectionRow>().AsNoTracking();

    // The connection a sync run read: a reconnect meanwhile changes the calendar or the credentials.
    private IQueryable<CalendarConnectionRow> Unchanged(CalendarConnection basis)
    {
        var url = basis.Calendar.AbsoluteUri;
        var secret = basis.Secret;
        return Connections().Where(row => row.AccountId == basis.AccountId && row.CalendarUrl == url && row.Secret == secret);
    }

    private IQueryable<CalendarEventRow> Events() => db.Set<CalendarEventRow>().AsNoTracking();
}
