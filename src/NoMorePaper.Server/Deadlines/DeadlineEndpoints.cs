using Microsoft.AspNetCore.Mvc;
using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Server.Accounts;
using NoMorePaper.Server.Classification;

namespace NoMorePaper.Server.Deadlines;

/// <summary>
/// The deadlines of the signed-in account (ADR-0028): <c>GET /api/deadlines?done=</c> lists the open ones (with the
/// done ones for <c>done=true</c>), <c>GET /api/deadlines/upcoming</c> feeds the start page, <c>GET|POST
/// /api/documents/{id}/deadlines</c> list and add those of one document, <c>POST /api/deadlines/{id}/confirm|dismiss|done|reopen</c>
/// and <c>PUT /api/deadlines/{id}</c> change one. A deadline of a document the account may not see answers 404 like one
/// that does not exist, one it sees but may not edit 403, an invalid or missing value (<see cref="DeadlineRequestBody"/>)
/// 400, a step that does not fit the state 409. An added deadline answers 201 with it.
/// </summary>
internal static class DeadlineEndpoints
{
    public static RouteGroupBuilder MapDeadlineEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/deadlines", ListAsync);
        api.MapGet("/deadlines/upcoming", UpcomingAsync);
        api.MapGet("/documents/{id:guid}/deadlines", ListForDocumentAsync);
        api.MapPost("/documents/{id:guid}/deadlines", AddAsync);
        var deadline = api.MapGroup("/deadlines/{id:guid}");
        deadline.MapPost("/confirm", (Guid id, ChangeDeadline change, AccountSessions sessions, HttpContext context, ILogger<ChangeDeadline> logger, CancellationToken cancellationToken) =>
            AnswerAsync("confirm", id, change.ConfirmAsync(id, cancellationToken), sessions, context, logger));
        deadline.MapPost("/dismiss", (Guid id, ChangeDeadline change, AccountSessions sessions, HttpContext context, ILogger<ChangeDeadline> logger, CancellationToken cancellationToken) =>
            AnswerAsync("dismiss", id, change.DismissAsync(id, cancellationToken), sessions, context, logger));
        deadline.MapPost("/done", (Guid id, ChangeDeadline change, AccountSessions sessions, HttpContext context, ILogger<ChangeDeadline> logger, CancellationToken cancellationToken) =>
            AnswerAsync("done", id, change.MarkDoneAsync(id, cancellationToken), sessions, context, logger));
        deadline.MapPost("/reopen", (Guid id, ChangeDeadline change, AccountSessions sessions, HttpContext context, ILogger<ChangeDeadline> logger, CancellationToken cancellationToken) =>
            AnswerAsync("reopen", id, change.ReopenAsync(id, cancellationToken), sessions, context, logger));
        deadline.MapPut("/", ChangeAsync);
        return api.MapDeadlineSettingsEndpoints();
    }

    private static async Task<IResult> ListAsync(
        ListDeadlines list, TimeProvider time, ILogger<ListDeadlines> logger, CancellationToken cancellationToken, [FromQuery] bool done = false)
    {
        var views = await list.ListAsync(done, cancellationToken).ConfigureAwait(false);
        logger.DeadlinesListed(done ? "with-done" : "open", views.Count);
        var today = DeadlineClock.Today(time.GetUtcNow());
        return Results.Ok(views.Select(view => view.ToDto(today)));
    }

    private static async Task<IResult> UpcomingAsync(GetUpcomingDeadlines get, TimeProvider time, ILogger<GetUpcomingDeadlines> logger, CancellationToken cancellationToken)
    {
        var upcoming = await get.GetAsync(cancellationToken).ConfigureAwait(false);
        logger.DeadlinesListed("upcoming", upcoming.Next.Count);
        return Results.Ok(upcoming.ToDto(DeadlineClock.Today(time.GetUtcNow())));
    }

    private static async Task<IResult> ListForDocumentAsync(
        Guid id, ListDocumentDeadlines list, TimeProvider time, ILogger<ListDocumentDeadlines> logger, CancellationToken cancellationToken)
    {
        var views = await list.ListAsync(id, cancellationToken).ConfigureAwait(false);
        if (views is null)
        {
            return ChangeResults.NotFound();
        }

        logger.DeadlinesListed("document", views.Count);
        var today = DeadlineClock.Today(time.GetUtcNow());
        return Results.Ok(views.Select(view => view.ToDto(today)));
    }

    private static async Task<IResult> AddAsync(
        Guid id, AddDeadline add, TimeProvider time, AccountSessions sessions, HttpContext context, ILogger<AddDeadline> logger,
        CancellationToken cancellationToken)
    {
        var body = await DeadlineRequestBody.ReadAsync<DeadlineCreateDto>(context.Request, cancellationToken).ConfigureAwait(false);
        if (body is null || DeadlineMapping.ToEdit(body.Kind, body.DueDate, body.DueTime, body.What) is not { } edit)
        {
            logger.DeadlineAnswered("add", id, ChangeOutcome.Invalid);
            return ChangeResults.Failure(ChangeOutcome.Invalid);
        }

        var added = await add.AddAsync(id, edit, cancellationToken).ConfigureAwait(false);
        logger.DeadlineAnswered("add", id, added.Outcome);
        return added is { Outcome: ChangeOutcome.Changed, Deadline: { } view }
            // No Location: a single deadline has no address of its own to read it back from.
            ? Results.Json(view.ToDto(DeadlineClock.Today(time.GetUtcNow())), statusCode: StatusCodes.Status201Created)
            : await added.Outcome.ToResultAsync(sessions, context).ConfigureAwait(false);
    }

    private static async Task<IResult> ChangeAsync(
        Guid id, ChangeDeadline change, AccountSessions sessions, HttpContext context, ILogger<ChangeDeadline> logger,
        CancellationToken cancellationToken)
    {
        var body = await DeadlineRequestBody.ReadAsync<DeadlineChangeDto>(context.Request, cancellationToken).ConfigureAwait(false);
        if (body is null || DeadlineMapping.ToEdit(body.Kind, body.DueDate, body.DueTime, body.What) is not { } edit)
        {
            logger.DeadlineAnswered("change", id, ChangeOutcome.Invalid);
            return ChangeResults.Failure(ChangeOutcome.Invalid);
        }

        return await AnswerAsync("change", id, change.ChangeAsync(id, edit, cancellationToken), sessions, context, logger).ConfigureAwait(false);
    }

    private static async Task<IResult> AnswerAsync(
        string action, Guid id, Task<ChangeOutcome> change, AccountSessions sessions, HttpContext context, ILogger logger)
    {
        var outcome = await change.ConfigureAwait(false);
        logger.DeadlineAnswered(action, id, outcome);
        return await outcome.ToResultAsync(sessions, context).ConfigureAwait(false);
    }
}
