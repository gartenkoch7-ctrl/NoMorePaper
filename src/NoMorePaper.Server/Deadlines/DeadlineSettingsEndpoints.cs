using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Server.Accounts;
using NoMorePaper.Server.Classification;

namespace NoMorePaper.Server.Deadlines;

/// <summary>
/// <c>GET/PUT /api/account/deadline-kinds</c>: how the signed-in account handles each kind of deadline (adoption
/// and lead time). The list has exactly one entry per kind; a lead time outside 0 to 90 days, an unknown or missing
/// value (<see cref="DeadlineRequestBody"/>), a missing or a doubled kind is 400. The change answers 204.
/// </summary>
internal static class DeadlineSettingsEndpoints
{
    public static RouteGroupBuilder MapDeadlineSettingsEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/account/deadline-kinds", GetAsync);
        api.MapPut("/account/deadline-kinds", ChangeAsync);
        return api;
    }

    private static async Task<IResult> GetAsync(GetDeadlineSettings get, CancellationToken cancellationToken) =>
        Results.Ok((await get.GetAsync(cancellationToken).ConfigureAwait(false)).Select(setting => setting.ToDto()));

    private static async Task<IResult> ChangeAsync(
        ChangeDeadlineSettings change, AccountSessions sessions, HttpContext context, ILogger<ChangeDeadlineSettings> logger,
        CancellationToken cancellationToken)
    {
        var body = await DeadlineRequestBody.ReadAsync<List<DeadlineKindSettingDto?>>(context.Request, cancellationToken).ConfigureAwait(false);
        var settings = body?.Select(dto => dto?.ToDomain()).ToList();
        if (settings is null || settings.Contains(null))
        {
            logger.DeadlineSettingsAnswered("change", ChangeOutcome.Invalid);
            return ChangeResults.Failure(ChangeOutcome.Invalid);
        }

        var outcome = await change.ChangeAsync([.. settings.OfType<DeadlineKindSetting>()], cancellationToken).ConfigureAwait(false);
        logger.DeadlineSettingsAnswered("change", outcome);
        return await outcome.ToResultAsync(sessions, context).ConfigureAwait(false);
    }
}
