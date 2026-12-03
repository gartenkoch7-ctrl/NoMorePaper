using NoMorePaper.Application.Integration;
using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Contracts.Integration.V1;
using NoMorePaper.Domain.Supply;
using NoMorePaper.Server.Integration;

namespace NoMorePaper.Server.Supply.Readings;

/// <summary>
/// <c>POST /api/v1/readings</c> for Home Assistant (ADR-0007, ADR-0029): one meter value per call, only with an API token
/// of the scope "write readings" (<see cref="ApiTokenRegistration.WritePolicy"/>); a token that reads gets 403, and the
/// token that writes cannot read anything. One value per meter and day: a second one replaces the day's value
/// unless a stronger source has it (<c>kept</c>). An unknown meter is 404, a refused value or day a validation
/// problem on <c>value</c> or <c>day</c>.
/// </summary>
internal static class ReadingsApiV1
{
    public static void MapReadingsV1(this IEndpointRouteBuilder app)
    {
        // A group of its own beside the read-only one: both are under /api/v1, but each asks for its own policy.
        var group = app.MapGroup("/api/v1/readings").RequireAuthorization(ApiTokenRegistration.WritePolicy);
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "private, no-store";
            return await next(context).ConfigureAwait(false);
        });
        group.MapPost("/", RecordAsync);
    }

    private static async Task<IResult> RecordAsync(
        ReadingV1Dto? body, HttpContext context, RecordReading record, ILogger<RecordReading> logger, CancellationToken cancellationToken)
    {
        if (ApiTokenClaims.Identity(context.User) is not { Scope: ApiTokenScope.WriteReadings } who)
        {
            return Results.Problem(title: "A valid API key is required.", statusCode: StatusCodes.Status401Unauthorized);
        }

        if (body is null)
        {
            return Refused("value");
        }

        // The token reads nothing, so it acts for the whole account: also the meters of its private contracts.
        var scope = new ReaderScope(who.AccountId, IncludePrivate: true);
        var result = await record.ForMeterAsync(
            body.MeterId, scope, new ReadingEntry(body.Day, body.Value, ReadingSource.HomeAssistant), cancellationToken).ConfigureAwait(false);
        logger.ApiReadingAnswered(who.TokenId, result.Outcome);
        return result.Outcome switch
        {
            RecordOutcome.MeterNotFound => Results.Problem(title: "No such meter.", statusCode: StatusCodes.Status404NotFound),
            RecordOutcome.InvalidValue => Refused("value"),
            RecordOutcome.InvalidDay => Refused("day"),
            RecordOutcome.Added => TypedResults.Ok(new ReadingResultV1Dto("added")),
            RecordOutcome.Replaced => TypedResults.Ok(new ReadingResultV1Dto("replaced")),
            _ => TypedResults.Ok(new ReadingResultV1Dto("kept")),
        };
    }

    private static IResult Refused(string field) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = ["invalid"] });
}
