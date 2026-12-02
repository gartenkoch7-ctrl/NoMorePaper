using Microsoft.EntityFrameworkCore;
using NoMorePaper.Application.Integration;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;
using NoMorePaper.Infrastructure.Deadlines;
using NoMorePaper.Infrastructure.Persistence;

namespace NoMorePaper.Infrastructure.Integration;

/// <summary>
/// Reads of the integration API in Postgres. EF queries only: the query filter on documents leaves out the trash
/// (<see cref="TrashSql.FilterName"/>), and every query starts from <see cref="Visible"/>, the privacy rule of
/// <see cref="Document.IsVisibleTo"/> narrowed by the token (F13).
/// </summary>
public sealed class EfIntegrationQueries(AppDbContext db) : IIntegrationQueries
{
    public async Task<IntegrationDocumentCounts> CountDocumentsAsync(ApiTokenIdentity who, DateTimeOffset newSince, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(who);
        var account = who.AccountId;
        var includePrivate = who.IncludePrivate;
        var since = newSince.ToUniversalTime();

        // The rule of "to review" (EfDocumentFieldsStore.ReviewFor), within what the token sees: the possible
        // original of a duplicate counts only if the token sees it too.
        var toReview = await Visible(who)
            .Where(document => document.OwnerId != null
                && (document.OwnerId == account || (!document.IsPrivate && document.Editors.Any(editor => editor.AccountId == account))))
            .Where(document => document.Recognition == RecognitionState.Automatic
                || (document.NeedsOwnerCheck && document.OwnerId == account)
                || document.SplitSuggestion != null
                || db.Documents.Any(other => other.Id == document.PossibleDuplicateOf
                    && (!other.IsPrivate || (includePrivate && other.OwnerId == account))))
            .CountAsync(cancellationToken)
            .ConfigureAwait(false);
        var newDocuments = await Visible(who).CountAsync(document => document.ReceivedAt >= since, cancellationToken).ConfigureAwait(false);
        return new IntegrationDocumentCounts(toReview, newDocuments);
    }

    public async Task<IReadOnlyList<VisibleDeadline>> OpenDeadlinesAsync(ApiTokenIdentity who, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(who);
        var rows = await (
                from deadline in db.Deadlines.AsNoTracking()
                join document in Visible(who) on deadline.DocumentId equals document.Id
                where deadline.State == DeadlineState.Open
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
        return [.. rows.Select(row => new VisibleDeadline(row.Deadline, row.Correspondent))];
    }

    public async Task<IReadOnlyList<DeadlineKindSetting>> KindSettingsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<DeadlineKindSettingRow>().AsNoTracking()
            .Where(row => row.AccountId == accountId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return [.. rows.Select(row => new DeadlineKindSetting(row.Kind, row.Adoption, row.LeadDays))];
    }

    // Shared documents, and the account's own private ones only when the token includes them. A document without
    // owner (M1, before setup) is never private.
    private IQueryable<Document> Visible(ApiTokenIdentity who)
    {
        var account = who.AccountId;
        var includePrivate = who.IncludePrivate;
        return db.Documents.AsNoTracking().Where(document => !document.IsPrivate || (includePrivate && document.OwnerId == account));
    }
}
