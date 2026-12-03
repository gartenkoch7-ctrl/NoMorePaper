using NoMorePaper.Application.Integration;
using NoMorePaper.Application.Supply.Alerts;
using NoMorePaper.Contracts.Integration.V1;
using NoMorePaper.Server.Supply.Alerts;

namespace NoMorePaper.Server.Integration;

/// <summary>
/// The integration API v1 for Home Assistant (ADR-0007, ADR-0028): <c>GET /api/v1/summary</c> and
/// <c>GET /api/v1/deadlines</c> and <c>GET /api/v1/contracts</c>, read-only, authenticated by API token alone (<see cref="ApiTokenRegistration.ReadPolicy"/>).
/// Its DTOs only ever gain fields; a breaking change gets <c>/api/v2</c> (F12).
/// </summary>
internal static class IntegrationEndpointsV1
{
    public static RouteGroupBuilder MapIntegrationEndpointsV1(this IEndpointRouteBuilder app)
    {
        var v1 = app.MapGroup("/api/v1").RequireAuthorization(ApiTokenRegistration.ReadPolicy);

        // The answers name correspondents and deadlines of the household: no cache along the way keeps them.
        v1.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "private, no-store";
            return await next(context).ConfigureAwait(false);
        });
        v1.MapGet("/summary", SummaryAsync);
        v1.MapGet("/deadlines", DeadlinesAsync);
        v1.MapGet("/contracts", ContractsAsync);
        return v1;
    }

    // M6 track G: the sensors "current price", "year cost" and "days to cancellation" of the Home Assistant integration.
    private static async Task<IResult> ContractsAsync(
        HttpContext context, ListIntegrationContracts contracts, ILogger<ListIntegrationContracts> logger, CancellationToken cancellationToken)
    {
        if (ApiTokenClaims.Identity(context.User) is not { } who)
        {
            return Unauthorized();
        }

        var listed = await contracts.ListAsync(who, cancellationToken).ConfigureAwait(false);
        logger.IntegrationContractsAnswered(who.TokenId, listed.Count);
        return TypedResults.Ok<IReadOnlyList<ContractV1Dto>>([.. listed.Select(contract => contract.ToV1())]);
    }

    private static async Task<IResult> SummaryAsync(HttpContext context, GetIntegrationSummary summary, CancellationToken cancellationToken)
    {
        if (ApiTokenClaims.Identity(context.User) is not { } who)
        {
            return Unauthorized();
        }

        return TypedResults.Ok((await summary.GetAsync(who, cancellationToken).ConfigureAwait(false)).ToV1());
    }

    private static async Task<IResult> DeadlinesAsync(HttpContext context, ListIntegrationDeadlines deadlines, CancellationToken cancellationToken)
    {
        if (ApiTokenClaims.Identity(context.User) is not { } who)
        {
            return Unauthorized();
        }

        var listed = await deadlines.ListAsync(who, cancellationToken).ConfigureAwait(false);
        return TypedResults.Ok<IReadOnlyList<DeadlineV1Dto>>([.. listed.Select(deadline => deadline.ToV1())]);
    }

    // Only reached if the policy changed: the policy lets nobody in without a token.
    private static IResult Unauthorized() =>
        Results.Problem(title: "A valid API key is required.", statusCode: StatusCodes.Status401Unauthorized);
}
