using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Calendar;

namespace NoMorePaper.Application.Accounts;

/// <summary>
/// The administrator removes a member; its sessions end at their next check. Its documents stay:
/// shared ones remain visible, private ones stay hidden from everybody. Its iCloud calendar is disconnected first,
/// as far as iCloud lets it.
/// </summary>
public sealed class RemoveMember(
    IAccountStore accounts, DisconnectCalendar calendar, ICalendarStore calendars, TimeProvider time, ICurrentAccount current,
    ILogger<RemoveMember> logger)
{
    /// <summary>
    /// How long the calendar may take: every event is one DELETE, all within the administrator's request. A member
    /// with very many events, or an iCloud that answers slowly, must not keep the request from ever finishing.
    /// </summary>
    private static readonly TimeSpan CalendarBudget = TimeSpan.FromSeconds(20);

    private const string UnreachableReason = "unreachable";
    private const string TimeoutReason = "timeout";
    private const string ReconnectedReason = "reconnected";

    // A connect by the member meanwhile is disconnected too, a few times at most.
    private const int Attempts = 3;

    public async Task<AccountResult> RemoveAsync(Guid memberId, CancellationToken cancellationToken)
    {
        if (!current.IsAdmin)
        {
            logger.AdministratorOnly(current.Id, "remove-member");
            return AccountResult.Fail(AccountStatus.Forbidden);
        }

        // The household would be left without anybody who can manage it.
        if (memberId == current.Id)
        {
            return AccountResult.Invalid(AccountProblem.CannotRemoveSelf);
        }

        // No calendar of an account that is not there (or gone meanwhile) is touched. Should the removal itself fail
        // after the disconnect (database), the member stays without calendar and can connect it again.
        if (!await accounts.ExistsAsync(memberId, cancellationToken).ConfigureAwait(false))
        {
            return AccountResult.Fail(AccountStatus.NotFound);
        }

        // Decided: from here on the removal runs to its end even when the administrator's request is aborted (page
        // closed while iCloud is slow); otherwise the member would keep its access and part of its events.
        var left = await DisconnectCalendarAsync(memberId).ConfigureAwait(false);

        if (!await accounts.RemoveAsync(memberId, CancellationToken.None).ConfigureAwait(false))
        {
            // Removed meanwhile by a second request of the administrator (confirmed twice): what was asked is done.
            return AccountResult.Success();
        }

        if (left is { } calendarLeft)
        {
            logger.MemberCalendarLeft(current.Id, memberId, calendarLeft.Reason, calendarLeft.Events);
        }

        logger.MemberRemoved(current.Id, memberId);
        return AccountResult.Success();
    }

    /// <summary>
    /// Removing the account takes its calendar connection and remembered events with it; afterwards nobody could take
    /// the events (title, link, alarm) out of the member's iCloud calendar (ADR-0012). So they are taken out first, with
    /// the same row locks against a running sync as when the member disconnects itself. The member's session stays
    /// valid until the removal, so it may connect again meanwhile: the connection is looked for again, a few times. A
    /// connect between that last look and the removal (milliseconds) would be taken along unseen; closing that
    /// gap would need the account delete under the connection's row lock (docs/kb/fristen.md).
    /// </summary>
    /// <returns>Why the calendar stays connected and at most how many events stay in it; <c>null</c> when it is disconnected.</returns>
    private async Task<(string Reason, int? Events)?> DisconnectCalendarAsync(Guid memberId)
    {
        // Best effort, removing wins: a member must lose access to the documents when the administrator says so, and
        // a removed member will not bring iCloud back or renew a refused app password. Blocking until iCloud answers
        // could keep the account for good, so the events then stay in the calendar and the warning says how many.
        // A refused password or event is no failure here: DisconnectCalendar removes the connection anyway (5921, 5919).
        // The budget counts from the start but ends only the requests to iCloud, never a database command halfway (the
        // account delete follows on the same connection).
        string reason;
        using var budget = new CancellationTokenSource(CalendarBudget, time);
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                budget.Token.ThrowIfCancellationRequested();
                var outcome = await calendar.DisconnectAccountAsync(memberId, budget.Token, CancellationToken.None).ConfigureAwait(false);
                if (outcome == CalendarDisconnectOutcome.Unreachable)
                {
                    reason = UnreachableReason;
                    break;
                }

                if (!await ConnectedAgainAsync(memberId).ConfigureAwait(false))
                {
                    return null;
                }

                if (attempt == Attempts)
                {
                    reason = ReconnectedReason;
                    break;
                }
            }
        }
        catch (OperationCanceledException) when (budget.IsCancellationRequested)
        {
            reason = TimeoutReason;
        }
        catch (Exception exception)
        {
            // The type only, as for a broken sync (5910): a message may carry an address or other content.
            reason = exception.GetType().Name;
        }

        // An upper bound: a pass cut short keeps the events it already deleted remembered.
        int? left = null;
        try
        {
            left = await calendars.CountEventsAsync(memberId, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Unknown then ("(null)" in the log); the removal itself still runs.
        }

        return (reason, left);
    }

    /// <summary>Whether the member connected anew while its calendar was disconnected.</summary>
    private async Task<bool> ConnectedAgainAsync(Guid memberId)
    {
        try
        {
            return await calendars.GetAsync(memberId, CancellationToken.None).ConfigureAwait(false) is not null;
        }
        catch (Exception)
        {
            // The disconnect itself went through; only the look for a connect meanwhile failed.
            return false;
        }
    }
}
