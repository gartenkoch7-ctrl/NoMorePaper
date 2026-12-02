using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Links;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Integration;

/// <summary>
/// The deadlines of <c>GET /api/v1/deadlines</c> (ADR-0028, F14): those that belong in the reminders of the
/// token's account by the same rule as its calendar (<see cref="DeadlineEligibility"/>), whose reminder day is at
/// most <see cref="LookAheadDays"/> days ahead. Overdue ones stay until somebody checks them off.
/// </summary>
public sealed class ListIntegrationDeadlines(
    IIntegrationQueries queries, IAppLinks links, TimeProvider clock, ILogger<ListIntegrationDeadlines> logger)
{
    /// <summary>How far ahead a reminder day may lie; covers every due date of the next 60 days.</summary>
    public const int LookAheadDays = 60;

    /// <returns>The deadlines by due date and time.</returns>
    public async Task<IReadOnlyList<IntegrationDeadline>> ListAsync(ApiTokenIdentity who, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(who);

        // The server's local day; the container's time zone decides until NoMorePaper:TimeZone exists (P1d/P2b).
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var settings = DeadlineDefaults.Complete(await queries.KindSettingsAsync(who.AccountId, cancellationToken).ConfigureAwait(false))
            .ToDictionary(setting => setting.Kind);
        var open = await queries.OpenDeadlinesAsync(who, cancellationToken).ConfigureAwait(false);

        // The query already left out what the token does not see, so every document here is visible.
        var listed = open
            .Select(found => (found, RemindOn: DeadlineEligibility.For(found.Deadline, documentVisible: true, settings[found.Deadline.Kind], today)))
            .Where(candidate => candidate.RemindOn is { } day && day <= today.AddDays(LookAheadDays))
            .Select(candidate => ToIntegration(candidate.found, candidate.RemindOn!.Value, today))
            .OrderBy(deadline => deadline.DueDate)
            .ThenBy(deadline => deadline.DueTime ?? TimeOnly.MinValue)
            .ThenBy(deadline => deadline.Id)
            .ToList();
        logger.DeadlinesRead(who.AccountId, listed.Count, open.Count);
        return listed.AsReadOnly();
    }

    private IntegrationDeadline ToIntegration(VisibleDeadline found, DateOnly remindOn, DateOnly today)
    {
        var deadline = found.Deadline;
        return new IntegrationDeadline(
            deadline.Id,
            deadline.Kind,
            deadline.DueDate,
            deadline.DueTime,
            DeadlineTitle.For(deadline.Kind, found.Correspondent),
            links.Document(deadline.DocumentId),
            remindOn,
            Confirmed: !deadline.IsAutomatic,
            Overdue: deadline.IsOverdue(today));
    }
}
