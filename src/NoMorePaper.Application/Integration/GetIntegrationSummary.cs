using Microsoft.Extensions.Logging;

namespace NoMorePaper.Application.Integration;

/// <summary>
/// The numbers of <c>GET /api/v1/summary</c> (ADR-0028, F14) as a token sees them. Open and overdue deadlines
/// are counted like the deadlines list counts them: every open one, whatever the account's adoption setting (F2).
/// </summary>
public sealed class GetIntegrationSummary(IIntegrationQueries queries, TimeProvider clock, ILogger<GetIntegrationSummary> logger)
{
    /// <summary>Documents received within this span count as new.</summary>
    public static readonly TimeSpan NewDocumentsSpan = TimeSpan.FromDays(7);

    public async Task<IntegrationCounts> GetAsync(ApiTokenIdentity who, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(who);

        // The server's local day; the container's time zone decides until NoMorePaper:TimeZone exists (P1d/P2b).
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var documents = await queries.CountDocumentsAsync(who, clock.GetUtcNow() - NewDocumentsSpan, cancellationToken).ConfigureAwait(false);
        var open = await queries.OpenDeadlinesAsync(who, cancellationToken).ConfigureAwait(false);
        var counts = new IntegrationCounts(
            documents.ToReview,
            documents.NewDocuments,
            open.Count(found => !found.Deadline.IsPast(today)),
            open.Count(found => found.Deadline.IsOverdue(today)));
        logger.SummaryRead(who.AccountId, counts.ToReview, counts.NewDocuments, counts.OpenDeadlines, counts.OverdueDeadlines);
        return counts;
    }
}
