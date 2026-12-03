using NoMorePaper.Application.Calendar;
using NoMorePaper.Contracts.Calendar;
using NoMorePaper.Server.Accounts;

namespace NoMorePaper.Server.Calendar;

/// <summary>
/// The signed-in account's iCloud calendar (ADR-0012): <c>GET /api/account/calendar</c> (state, never the Apple ID
/// or password), <c>PUT</c> connects (204), <c>DELETE</c> takes the events out and disconnects (204). A connect
/// iCloud refuses is 400 with <c>errors: { appPassword: [auth] }</c>, one that cannot reach iCloud 400 with
/// <c>errors: { appleId: [unreachable] }</c>, a missing or too long value 400 with <c>errors: { appleId: [invalid] }</c>
/// or <c>errors: { appPassword: [invalid] }</c> (an empty body: Apple ID).
/// A disconnect while iCloud cannot be reached is 502 and keeps the connection; without a connection it is 204 too.
/// </summary>
internal static class CalendarEndpoints
{
    public const string AppleIdField = "appleId";
    public const string PasswordField = "appPassword";

    public static RouteGroupBuilder MapCalendarEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/account/calendar", GetAsync);
        api.MapPut("/account/calendar", ConnectAsync);
        api.MapDelete("/account/calendar", DisconnectAsync);
        return api;
    }

    private static async Task<IResult> GetAsync(GetCalendarStatus get, CancellationToken cancellationToken)
    {
        var state = await get.GetAsync(cancellationToken).ConfigureAwait(false);
        return Results.Ok(state is null
            ? new CalendarConnectionDto(CalendarStatusDto.NotConnected, null, 0)
            : new CalendarConnectionDto(ToDto(state.Status), state.LastSyncAt, state.EventCount));
    }

    private static async Task<IResult> ConnectAsync(
        CalendarConnectRequestDto? body, ConnectCalendar connect, AccountSessions sessions, HttpContext context,
        ILogger<ConnectCalendar> logger, CancellationToken cancellationToken)
    {
        // An empty body is an empty Apple ID; the use case still checks the account first.
        if (body is null)
        {
            logger.CalendarBodyInvalid();
        }

        var outcome = await connect.ConnectAsync(body?.AppleId, body?.AppPassword, cancellationToken).ConfigureAwait(false);
        logger.ConnectAnswered(outcome);
        return outcome switch
        {
            CalendarConnectOutcome.Connected => Results.NoContent(),
            CalendarConnectOutcome.AuthRefused => Refused(PasswordField, "auth"),
            CalendarConnectOutcome.Unreachable => Refused(AppleIdField, "unreachable"),
            CalendarConnectOutcome.AccountGone => await sessions.EndRemovedAsync(context).ConfigureAwait(false),
            CalendarConnectOutcome.InvalidPassword => Refused(PasswordField, "invalid"),
            _ => Refused(AppleIdField, "invalid"),
        };
    }

    private static async Task<IResult> DisconnectAsync(
        DisconnectCalendar disconnect, AccountSessions sessions, HttpContext context, ILogger<DisconnectCalendar> logger,
        CancellationToken cancellationToken)
    {
        var outcome = await disconnect.DisconnectAsync(cancellationToken).ConfigureAwait(false);
        logger.DisconnectAnswered(outcome);
        return outcome switch
        {
            CalendarDisconnectOutcome.Disconnected or CalendarDisconnectOutcome.NotConnected => Results.NoContent(),
            CalendarDisconnectOutcome.AccountGone => await sessions.EndRemovedAsync(context).ConfigureAwait(false),
            _ => Results.Problem(title: "iCloud is not reachable; the calendar stays connected.", statusCode: StatusCodes.Status502BadGateway),
        };
    }

    private static CalendarStatusDto ToDto(CalendarSyncStatus status) => status switch
    {
        CalendarSyncStatus.Ok => CalendarStatusDto.Ok,
        CalendarSyncStatus.AuthFailed => CalendarStatusDto.AuthFailed,
        CalendarSyncStatus.Throttled => CalendarStatusDto.Throttled,
        _ => CalendarStatusDto.Failing,
    };

    private static IResult Refused(string field, string word) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [word] });
}
