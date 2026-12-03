using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Server.Accounts;
using NoMorePaper.Server.Classification;
using NoMorePaper.Server.Deadlines;

namespace NoMorePaper.Server.Contracts;

/// <summary>
/// The utility contracts of the signed-in account (ADR-0014, ADR-0029): <c>GET /api/contracts</c> lists them with the cost
/// overview, <c>GET /api/contracts/{id}</c> reads one, <c>POST /api/contracts</c> adds one by hand (201 with it),
/// <c>PUT /api/contracts/{id}</c> changes, <c>POST .../confirm</c> and <c>.../end</c> change its state, <c>DELETE
/// /api/contracts/{id}</c> throws a suggestion away, <c>POST|DELETE .../documents</c> put a document on it or take it off,
/// <c>POST .../cancellation-deadline</c> enters the next cancellation date as a deadline (201 with it). A contract the
/// account may not see answers 404 like one that does not exist (ADR-0023), one it sees but does not own 403, an invalid
/// or missing value 400, a step the state does not allow 409.
/// </summary>
internal static class ContractsEndpoints
{
    public static RouteGroupBuilder MapContractEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/contracts", ListAsync);
        api.MapPost("/contracts", CreateAsync);
        var contract = api.MapGroup("/contracts/{id:guid}");
        contract.MapGet("/", GetAsync);
        contract.MapPut("/", EditAsync);
        contract.MapDelete("/", (Guid id, ChangeContract change, AccountSessions sessions, HttpContext context, ILogger<ChangeContract> logger, CancellationToken cancellationToken) =>
            AnswerAsync("discard", id, change.DiscardAsync(id, cancellationToken), sessions, context, logger));
        contract.MapPost("/confirm", (Guid id, ChangeContract change, AccountSessions sessions, HttpContext context, ILogger<ChangeContract> logger, CancellationToken cancellationToken) =>
            AnswerAsync("confirm", id, change.ConfirmAsync(id, cancellationToken), sessions, context, logger));
        contract.MapPost("/end", EndAsync);
        contract.MapPost("/documents", LinkAsync);
        contract.MapDelete("/documents/{documentId:guid}", (Guid id, Guid documentId, ChangeContractDocuments change, AccountSessions sessions, HttpContext context, ILogger<ChangeContractDocuments> logger, CancellationToken cancellationToken) =>
            AnswerAsync("unlink", id, change.UnlinkAsync(id, documentId, cancellationToken), sessions, context, logger));
        contract.MapPost("/cancellation-deadline", DeadlineAsync);
        contract.MapContractReviewEndpoints();
        return api;
    }

    private static async Task<IResult> ListAsync(ListContracts list, ILogger<ListContracts> logger, CancellationToken cancellationToken)
    {
        var contracts = await list.ListAsync(cancellationToken).ConfigureAwait(false);
        logger.ContractsListed(contracts.Contracts.Count, contracts.Costs.Count);
        return Results.Ok(contracts.ToListDto());
    }

    private static async Task<IResult> GetAsync(Guid id, GetContract get, ILogger<GetContract> logger, CancellationToken cancellationToken)
    {
        var detail = await get.GetAsync(id, cancellationToken).ConfigureAwait(false);
        logger.ContractRead(id, detail is not null);
        return detail is null ? ChangeResults.NotFound() : Results.Ok(detail.ToDetailDto());
    }

    private static async Task<IResult> CreateAsync(
        CreateContract create, GetContract get, AccountSessions sessions, HttpContext context, ILogger<CreateContract> logger, CancellationToken cancellationToken)
    {
        var body = await DeadlineRequestBody.ReadAsync<ContractSaveDto>(context.Request, cancellationToken).ConfigureAwait(false);
        if (body?.ToEdit() is not { } edit)
        {
            logger.ContractAnswered("create", Guid.Empty, ChangeOutcome.Invalid);
            return ChangeResults.Failure(ChangeOutcome.Invalid);
        }

        var created = await create.CreateAsync(edit, cancellationToken).ConfigureAwait(false);
        logger.ContractAnswered("create", created.ContractId ?? Guid.Empty, created.Outcome);
        if (created is not { Outcome: ChangeOutcome.Changed, ContractId: { } id })
        {
            return await created.Outcome.ToResultAsync(sessions, context).ConfigureAwait(false);
        }

        // Read back like any view, with the Location of the new contract's page.
        var detail = await get.GetAsync(id, cancellationToken).ConfigureAwait(false);
        return detail is null ? ChangeResults.NotFound() : Results.Created($"/api/contracts/{id}", detail.ToDetailDto());
    }

    private static async Task<IResult> EditAsync(
        Guid id, ChangeContract change, AccountSessions sessions, HttpContext context, ILogger<ChangeContract> logger, CancellationToken cancellationToken)
    {
        var body = await DeadlineRequestBody.ReadAsync<ContractSaveDto>(context.Request, cancellationToken).ConfigureAwait(false);
        if (body?.ToEdit() is not { } edit)
        {
            logger.ContractAnswered("edit", id, ChangeOutcome.Invalid);
            return ChangeResults.Failure(ChangeOutcome.Invalid);
        }

        return await AnswerAsync("edit", id, change.EditAsync(id, edit, cancellationToken), sessions, context, logger).ConfigureAwait(false);
    }

    private static async Task<IResult> EndAsync(
        Guid id, ChangeContract change, AccountSessions sessions, HttpContext context, ILogger<ChangeContract> logger, CancellationToken cancellationToken)
    {
        var body = await DeadlineRequestBody.ReadAsync<ContractEndDto>(context.Request, cancellationToken).ConfigureAwait(false);
        if (body is null)
        {
            logger.ContractAnswered("end", id, ChangeOutcome.Invalid);
            return ChangeResults.Failure(ChangeOutcome.Invalid);
        }

        return await AnswerAsync("end", id, change.EndAsync(id, body.LastDay, cancellationToken), sessions, context, logger).ConfigureAwait(false);
    }

    private static async Task<IResult> LinkAsync(
        Guid id, ChangeContractDocuments change, AccountSessions sessions, HttpContext context, ILogger<ChangeContractDocuments> logger,
        CancellationToken cancellationToken)
    {
        var body = await DeadlineRequestBody.ReadAsync<ContractDocumentLinkDto>(context.Request, cancellationToken).ConfigureAwait(false);
        if (body is null || body.DocumentId == Guid.Empty)
        {
            logger.ContractAnswered("link", id, ChangeOutcome.Invalid);
            return ChangeResults.Failure(ChangeOutcome.Invalid);
        }

        return await AnswerAsync("link", id, change.LinkAsync(id, body.DocumentId, cancellationToken), sessions, context, logger).ConfigureAwait(false);
    }

    private static async Task<IResult> DeadlineAsync(
        Guid id, SetCancellationDeadline set, TimeProvider time, AccountSessions sessions, HttpContext context, ILogger<SetCancellationDeadline> logger,
        CancellationToken cancellationToken)
    {
        var added = await set.SetAsync(id, cancellationToken).ConfigureAwait(false);
        logger.ContractAnswered("cancellation-deadline", id, added.Outcome);
        return added is { Outcome: ChangeOutcome.Changed, Deadline: { } view }
            ? Results.Json(view.ToDto(DeadlineClock.Today(time.GetUtcNow())), statusCode: StatusCodes.Status201Created)
            : await added.Outcome.ToResultAsync(sessions, context).ConfigureAwait(false);
    }

    private static async Task<IResult> AnswerAsync(
        string action, Guid id, Task<ChangeOutcome> change, AccountSessions sessions, HttpContext context, ILogger logger)
    {
        var outcome = await change.ConfigureAwait(false);
        logger.ContractAnswered(action, id, outcome);
        return await outcome.ToResultAsync(sessions, context).ConfigureAwait(false);
    }
}
