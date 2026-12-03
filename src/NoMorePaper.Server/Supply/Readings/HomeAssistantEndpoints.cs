using NoMorePaper.Application.Accounts;
using NoMorePaper.Application.Supply.Readings.HomeAssistant;
using NoMorePaper.Contracts.Supply;
using NoMorePaper.Server.Accounts;

namespace NoMorePaper.Server.Supply.Readings;

/// <summary>
/// Home Assistant as a meter source of the signed-in account (ADR-0029, way 2): <c>GET /api/readings/home-assistant</c>
/// (address, whether a token is stored, the sensors; never the token), <c>PUT</c> saves address and token (204; a
/// refused one is a validation problem on <c>address</c> or <c>accessToken</c>), <c>DELETE</c> removes the source,
/// <c>PUT .../mappings/{contractId}</c> assigns a sensor, <c>POST .../test</c> tests the connection.
/// </summary>
internal static class HomeAssistantEndpoints
{
    public static RouteGroupBuilder MapHomeAssistantEndpoints(this RouteGroupBuilder readings)
    {
        var group = readings.MapGroup("/home-assistant");

        // The answers name providers and a local address, and the test the sensors of the household: not cached.
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context).ConfigureAwait(false);
        });
        group.MapGet("/", GetAsync);
        group.MapPut("/", SaveAsync);
        group.MapDelete("/", DisconnectAsync);
        group.MapPut("/mappings/{contractId:guid}", SetMappingAsync);
        group.MapPost("/test", TestAsync);
        return readings;
    }

    private static async Task<IResult> GetAsync(GetHaSource get, ILogger<GetHaSource> logger, CancellationToken cancellationToken)
    {
        var view = await get.GetAsync(cancellationToken).ConfigureAwait(false);
        logger.HaSourceAnswered("get");
        return TypedResults.Ok(view.ToDto());
    }

    private static async Task<IResult> SaveAsync(
        HaSourceSaveDto? body, SaveHaSource save, AccountSessions sessions, HttpContext context, ILogger<SaveHaSource> logger,
        CancellationToken cancellationToken)
    {
        var outcome = await save.SaveAsync(body?.Address, body?.AccessToken, cancellationToken).ConfigureAwait(false);
        logger.HaSaveAnswered(outcome);
        return outcome switch
        {
            HaSaveOutcome.Saved => Results.NoContent(),
            HaSaveOutcome.AccountGone => await sessions.EndRemovedAsync(context).ConfigureAwait(false),
            HaSaveOutcome.InvalidAddress => Refused("address"),
            _ => Refused("accessToken"),
        };
    }

    private static async Task<IResult> DisconnectAsync(DisconnectHaSource disconnect, ILogger<DisconnectHaSource> logger, CancellationToken cancellationToken)
    {
        await disconnect.DisconnectAsync(cancellationToken).ConfigureAwait(false);
        logger.HaSourceAnswered("disconnect");
        return Results.NoContent();
    }

    private static async Task<IResult> SetMappingAsync(
        Guid contractId, HaMappingSaveDto? body, SetHaMapping set, ILogger<SetHaMapping> logger, CancellationToken cancellationToken)
    {
        var outcome = await set.SetAsync(contractId, body?.Sensor, cancellationToken).ConfigureAwait(false);
        logger.HaMappingAnswered(outcome);
        return outcome switch
        {
            HaMappingOutcome.Saved => Results.NoContent(),
            HaMappingOutcome.InvalidSensor => Refused("sensor"),
            HaMappingOutcome.NoSource => Results.Problem(title: "Set up Home Assistant first.", statusCode: StatusCodes.Status409Conflict),
            _ => AccountResponses.NotFound(),
        };
    }

    private static async Task<IResult> TestAsync(TestHaSource test, ILogger<TestHaSource> logger, CancellationToken cancellationToken)
    {
        var result = await test.TestAsync(cancellationToken).ConfigureAwait(false);
        if (result is null)
        {
            return Results.Problem(title: "Set up Home Assistant first.", statusCode: StatusCodes.Status409Conflict);
        }

        logger.HaTestAnswered(result.Connection);
        return TypedResults.Ok(result.ToDto());
    }

    private static IResult Refused(string field) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = ["invalid"] });
}
