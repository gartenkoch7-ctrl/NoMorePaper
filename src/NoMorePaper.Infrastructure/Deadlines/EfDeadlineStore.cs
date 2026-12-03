using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Infrastructure.Calendar;
using NoMorePaper.Infrastructure.Persistence;

namespace NoMorePaper.Infrastructure.Deadlines;

/// <summary>
/// Deadlines in Postgres. Every read filters by the viewer in SQL: a deadline counts only if its document
/// is the viewer's or not private (the rule of <c>Document.IsVisibleTo</c>, as in <c>EfDocumentFieldsStore</c>) and
/// not in the trash (the named query filter on documents, <see cref="TrashSql"/>).
/// </summary>
public sealed partial class EfDeadlineStore(AppDbContext db) : IDeadlineStore
{
    public async Task<IReadOnlyList<DeadlineView>> ListVisibleAsync(
        Guid viewerId, DateOnly? from, DateOnly? to, bool includeDone, CancellationToken cancellationToken)
    {
        var query = VisibleTo(viewerId).Where(deadline => deadline.State == DeadlineState.Open || (includeDone && deadline.State == DeadlineState.Done));
        if (from is { } first)
        {
            query = query.Where(deadline => deadline.DueDate >= first);
        }

        if (to is { } last)
        {
            query = query.Where(deadline => deadline.DueDate <= last);
        }

        return await ToViewsAsync(query, viewerId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DeadlineView>?> ForDocumentAsync(Guid documentId, Guid viewerId, CancellationToken cancellationToken)
    {
        var visible = await db.Documents.AsNoTracking()
            .AnyAsync(document => document.Id == documentId && (document.OwnerId == viewerId || !document.IsPrivate), cancellationToken)
            .ConfigureAwait(false);
        return visible
            ? await ToViewsAsync(VisibleTo(viewerId).Where(deadline => deadline.DocumentId == documentId), viewerId, cancellationToken).ConfigureAwait(false)
            : null;
    }

    public async Task<IReadOnlyList<DeadlineView>> ForDocumentsAsync(
        IReadOnlyCollection<Guid> documentIds, Guid viewerId, CancellationToken cancellationToken) =>
        documentIds.Count == 0
            ? []
            : await ToViewsAsync(VisibleTo(viewerId).Where(deadline => documentIds.Contains(deadline.DocumentId)), viewerId, cancellationToken).ConfigureAwait(false);

    public async Task<UpcomingDeadlines> UpcomingAsync(Guid viewerId, DateOnly today, int days, int max, CancellationToken cancellationToken)
    {
        var last = today.AddDays(days);
        var next = await ToViewsAsync(
                VisibleTo(viewerId).Where(deadline => deadline.State == DeadlineState.Open && deadline.DueDate >= today && deadline.DueDate <= last),
                viewerId,
                cancellationToken,
                max)
            .ConfigureAwait(false);

        // An appointment or an expiry that is over is past, not overdue (Deadline.IsOverdue).
        var overdue = await VisibleTo(viewerId)
            .CountAsync(
                deadline => deadline.State == DeadlineState.Open && deadline.DueDate < today
                    && deadline.Kind != DeadlineKind.Appointment && deadline.Kind != DeadlineKind.Expiry,
                cancellationToken)
            .ConfigureAwait(false);
        return new UpcomingDeadlines(overdue, next);
    }

    public async Task<DeadlineView?> GetAsync(Guid deadlineId, Guid viewerId, CancellationToken cancellationToken) =>
        (await ToViewsAsync(VisibleTo(viewerId).Where(deadline => deadline.Id == deadlineId), viewerId, cancellationToken).ConfigureAwait(false))
            .SingleOrDefault();

    public async Task<Guid?> FindDocumentIdAsync(Guid deadlineId, Guid viewerId, CancellationToken cancellationToken) =>
        await VisibleTo(viewerId).Where(deadline => deadline.Id == deadlineId)
            .Select(deadline => (Guid?)deadline.DocumentId)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<Deadline?> FindAsync(Guid deadlineId, CancellationToken cancellationToken) =>
        db.Deadlines.SingleOrDefaultAsync(deadline => deadline.Id == deadlineId, cancellationToken);

    public async Task<IReadOnlyList<Deadline>> FindOfDocumentAsync(Guid documentId, CancellationToken cancellationToken) =>
        await db.Deadlines.Where(deadline => deadline.DocumentId == documentId).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task AddAsync(Deadline deadline, CancellationToken cancellationToken)
    {
        db.Deadlines.Add(deadline);
        return Task.CompletedTask;
    }

    // The deadlines of documents the viewer may see; the trash filter of documents applies inside the subquery.
    private IQueryable<Deadline> VisibleTo(Guid viewerId) =>
        db.Deadlines.AsNoTracking().Where(deadline =>
            db.Documents.Any(document => document.Id == deadline.DocumentId && (document.OwnerId == viewerId || !document.IsPrivate)));

    // Earliest first; the document, its correspondent, the editing right and the calendar entry come with each in one query.
    private async Task<IReadOnlyList<DeadlineView>> ToViewsAsync(
        IQueryable<Deadline> deadlines, Guid viewerId, CancellationToken cancellationToken, int? max = null)
    {
        var rows = from deadline in deadlines
                   join document in db.Documents.AsNoTracking() on deadline.DocumentId equals document.Id
                   select new DeadlineRow
                   {
                       Deadline = deadline,
                       DocumentTitle = document.Title,
                       Correspondent = db.Correspondents.Where(entry => entry.Id == document.CorrespondentId).Select(entry => entry.Name).FirstOrDefault(),

                       // The editing rule of Document.CanEdit as SQL; the trash is out already.
                       CanEdit = document.OwnerId != null
                           && (document.OwnerId == viewerId
                               || (!document.IsPrivate && document.Editors.Any(editor => editor.AccountId == viewerId))),
                       InCalendar = db.Set<CalendarEventRow>().Any(entry => entry.AccountId == viewerId && entry.DeadlineId == deadline.Id
                           && entry.ContentHash != Application.Calendar.CalendarEventHash.Pending),
                   };
        var ordered = rows.OrderBy(row => row.Deadline.DueDate).ThenBy(row => row.Deadline.DueTime).ThenBy(row => row.Deadline.Id).AsQueryable();
        if (max is { } limit)
        {
            ordered = ordered.Take(limit);
        }

        var found = await ordered.ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. found.Select(row => new DeadlineView(row.Deadline, row.DocumentTitle, row.Correspondent, row.CanEdit, row.InCalendar))];
    }
}
