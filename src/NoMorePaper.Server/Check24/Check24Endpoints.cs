using NoMorePaper.Application.Check24;
using NoMorePaper.Contracts.Check24;
using NoMorePaper.Server.Deadlines;

namespace NoMorePaper.Server.Check24;

/// <summary>
/// <c>POST /api/check24/link</c>: builds the CHECK24 address the dialog shows before the user opens it (ADR-0029).
/// Pure computation: nothing is stored and CHECK24 is never called from here. The values come in the body, so the
/// postcode is not in any URL. A body that is not a complete request (missing property, unknown commodity or unit)
/// is 400; everything else answers 200 with the outcome, an invalid value included, so the dialog can name it.
/// </summary>
internal static class Check24Endpoints
{
    private const string LogCategory = "NoMorePaper.Server.Check24.Check24Endpoints";

    public static RouteGroupBuilder MapCheck24Endpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/check24/link", LinkAsync);
        return api;
    }

    private static async Task<IResult> LinkAsync(HttpContext context, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var logger = loggers.CreateLogger(LogCategory);
        var body = await DeadlineRequestBody.ReadAsync<PriceComparisonRequestDto>(context.Request, cancellationToken).ConfigureAwait(false);
        if (body?.ToDomain() is not { } request)
        {
            logger.Check24RequestInvalid();
            return Results.BadRequest();
        }

        var link = Check24LinkBuilder.Build(request);
        logger.Check24LinkBuilt(link.Commodity, link.Outcome);
        return Results.Ok(link.ToDto());
    }
}
