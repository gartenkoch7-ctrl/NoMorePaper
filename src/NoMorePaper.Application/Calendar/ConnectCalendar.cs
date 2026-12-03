using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Accounts;

namespace NoMorePaper.Application.Calendar;

/// <summary>
/// Connects the signed-in account's iCloud calendar (ADR-0012): the credentials are first tried by finding the
/// calendar "NoMorePaper" (made when missing), and only then stored, the Apple ID and the app-specific password
/// together and encrypted (<see cref="CalendarSecrets"/>). Connecting again replaces them; the same calendar keeps
/// its events, and a refused password no longer stops the sync.
/// </summary>
public sealed class ConnectCalendar(
    ICalendarClient client, ICalendarStore store, CalendarSecrets secrets, ICurrentAccount current, TimeProvider clock,
    ILogger<ConnectCalendar> logger)
{
    /// <summary>An e-mail address is at most this long (RFC 5321); a phone number is far shorter.</summary>
    public const int MaxAppleIdLength = 254;

    /// <summary>App-specific passwords are 19 characters; anything far longer is no such password.</summary>
    public const int MaxPasswordLength = 128;

    public async Task<CalendarConnectOutcome> ConnectAsync(string? appleId, string? appPassword, CancellationToken cancellationToken)
    {
        var accountId = current.Id;
        if (!await current.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            return CalendarConnectOutcome.AccountGone;
        }

        var id = appleId?.Trim() ?? string.Empty;
        var password = appPassword?.Trim() ?? string.Empty;
        var invalid = id.Length is 0 or > MaxAppleIdLength ? CalendarConnectOutcome.InvalidAppleId
            : password.Length is 0 or > MaxPasswordLength ? CalendarConnectOutcome.InvalidPassword
            : (CalendarConnectOutcome?)null;
        if (invalid is { } outcome)
        {
            logger.ConnectInvalid(accountId, outcome);
            return outcome;
        }

        var credentials = new CalendarCredentials(id, password);
        Uri calendar;
        try
        {
            calendar = await client.DiscoverAsync(credentials, cancellationToken).ConfigureAwait(false);
        }
        catch (CalendarException exception)
        {
            logger.ConnectFailed(accountId, exception.Problem);
            return exception.Problem == CalendarProblem.Auth ? CalendarConnectOutcome.AuthRefused : CalendarConnectOutcome.Unreachable;
        }

        await store.ConnectAsync(accountId, calendar, secrets.Protect(credentials), clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        logger.CalendarConnected(accountId);
        return CalendarConnectOutcome.Connected;
    }
}
