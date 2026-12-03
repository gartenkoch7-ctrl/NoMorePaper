using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Supply.Alerts;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Server.Accounts;
using NoMorePaper.Server.Classification;
using NoMorePaper.Server.Deadlines;

namespace NoMorePaper.Server.Supply.Alerts;

/// <summary>
/// The notes about contracts behind the cookie (M6 track G): <c>GET /api/contracts/{id}/alerts</c> answers the notes of one
/// contract by the account's settings (an unknown or invisible contract is 404, ADR-0023; an inactive one has none),
/// <c>GET|PUT /api/alert-settings</c> read and replace the account's settings (PUT: 204; 400 for a body that is no complete
/// setting or a threshold out of range). Percent and factor come in the body.
/// </summary>
internal static class AlertsEndpoints
{
    public static RouteGroupBuilder MapAlertsEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/contracts/{id:guid}/alerts", AlertsAsync);
        api.MapGet("/alert-settings", GetSettingsAsync);
        api.MapPut("/alert-settings", PutSettingsAsync);
        return api;
    }

    private static async Task<IResult> AlertsAsync(Guid id, GetContractAlerts get, ILogger<GetContractAlerts> logger, CancellationToken cancellationToken)
    {
        var alerts = await get.GetAsync(id, cancellationToken).ConfigureAwait(false);
        logger.AlertsAnswered(id, alerts is not null, alerts?.Count ?? 0);
        return alerts is null ? ChangeResults.NotFound() : Results.Ok(alerts.Select(alert => alert.ToDto()).ToList());
    }

    private static async Task<IResult> GetSettingsAsync(AccountAlertSettings settings, ILogger<AccountAlertSettings> logger, CancellationToken cancellationToken)
    {
        var chosen = await settings.GetAsync(cancellationToken).ConfigureAwait(false);
        logger.AlertSettingsAnswered("get", ChangeOutcome.Changed);
        return Results.Ok(chosen.ToDto());
    }

    private static async Task<IResult> PutSettingsAsync(
        AccountAlertSettings settings, AccountSessions sessions, HttpContext context, ILogger<AccountAlertSettings> logger, CancellationToken cancellationToken)
    {
        var body = await DeadlineRequestBody.ReadAsync<AlertSettingsDto>(context.Request, cancellationToken).ConfigureAwait(false);
        if (body is null)
        {
            logger.AlertSettingsBodyInvalid();
            return ChangeResults.Failure(ChangeOutcome.Invalid);
        }

        var outcome = await settings.SaveAsync(body.ToSettings(), cancellationToken).ConfigureAwait(false);
        logger.AlertSettingsAnswered("put", outcome);
        return await outcome.ToResultAsync(sessions, context).ConfigureAwait(false);
    }
}
