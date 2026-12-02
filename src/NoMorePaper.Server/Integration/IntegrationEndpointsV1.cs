using NoMorePaper.Application.Integration;
using NoMorePaper.Contracts.Integration.V1;

namespace NoMorePaper.Server.Integration;

/// <summary>
/// The integration API v1 for Home Assistant (ADR-0007, ADR-0028): <c>GET /api/v1/summary</c> and
/// <c>GET /api/v1/deadlines</c>, read-only, authenticated by API token alone (<see cref="ApiTokenRegistration.ReadPolicy"/>).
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
        return v1;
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
