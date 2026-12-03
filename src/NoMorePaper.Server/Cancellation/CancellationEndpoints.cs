using NoMorePaper.Application.Cancellation;
using NoMorePaper.Application.Classification;
using NoMorePaper.Contracts.Cancellation;
using NoMorePaper.Contracts.Contracts;
using NoMorePaper.Server.Accounts;
using NoMorePaper.Server.Classification;
using NoMorePaper.Server.Deadlines;

namespace NoMorePaper.Server.Cancellation;

/// <summary>
/// The cancellation letter of a contract and the addresses of the account (ADR-0029, M6 track E):
/// <c>POST /api/contracts/{id}/cancellation/preview</c> answers the letter as text (200, also with missing values, which it
/// names), <c>POST /api/contracts/{id}/cancellation</c> makes the PDF and puts it on the contract (201 with the document;
/// 400 when a mandatory value is missing), <c>GET|PUT /api/addresses</c> read and replace the account's own addresses
/// (sender, supply point; stored encrypted). Only the contract's owner prepares a letter: 404 for a contract the account
/// does not see, 403 when it is not the owner, 400 for a body that is no complete request or a value that is too long.
/// The values come in the body, never in a URL.
/// </summary>
internal static class CancellationEndpoints
{
    private const string LogCategory = "NoMorePaper.Server.Cancellation.CancellationEndpoints";

    public static RouteGroupBuilder MapCancellationEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/contracts/{id:guid}/cancellation/preview", (Guid id, CancellationLetters letters, AccountSessions sessions, HttpContext context, ILoggerFactory loggers, CancellationToken ct) =>
            LetterAsync("preview", id, letters, sessions, context, loggers, create: false, ct));
        api.MapPost("/contracts/{id:guid}/cancellation", (Guid id, CancellationLetters letters, AccountSessions sessions, HttpContext context, ILoggerFactory loggers, CancellationToken ct) =>
            LetterAsync("create", id, letters, sessions, context, loggers, create: true, ct));
        api.MapGet("/addresses", GetAddressesAsync);
        api.MapPut("/addresses", PutAddressesAsync);
        return api;
    }

    private static async Task<IResult> LetterAsync(
        string action, Guid id, CancellationLetters letters, AccountSessions sessions, HttpContext context, ILoggerFactory loggers, bool create, CancellationToken cancellationToken)
    {
        var logger = loggers.CreateLogger(LogCategory);
        var body = await DeadlineRequestBody.ReadAsync<CancellationRequestDto>(context.Request, cancellationToken).ConfigureAwait(false);
        if (body?.ToDomain() is not { } parsed)
        {
            logger.CancellationBodyInvalid(action, id);
            return ChangeResults.Failure(ChangeOutcome.Invalid);
        }

        var (kind, sender) = parsed;
        var answer = create
            ? await letters.CreateAsync(id, kind, sender, cancellationToken).ConfigureAwait(false)
            : await letters.PreviewAsync(id, kind, sender, cancellationToken).ConfigureAwait(false);
        logger.CancellationAnswered(action, id, answer.Outcome, answer.Letter?.Missing.Count ?? 0);
        if (answer.Outcome != ChangeOutcome.Changed)
        {
            return await answer.Outcome.ToResultAsync(sessions, context).ConfigureAwait(false);
        }

        return create
            ? Results.Json(new CancellationCreatedDto(answer.DocumentId!.Value), statusCode: StatusCodes.Status201Created)
            : Results.Ok(answer.Letter!.ToPreviewDto());
    }

    private static async Task<IResult> GetAddressesAsync(AccountAddressSettings settings, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var addresses = await settings.GetAsync(cancellationToken).ConfigureAwait(false);
        loggers.CreateLogger(LogCategory).AddressesAnswered("get", ChangeOutcome.Changed);
        return Results.Ok(addresses.ToDto());
    }

    private static async Task<IResult> PutAddressesAsync(
        AccountAddressSettings settings, AccountSessions sessions, HttpContext context, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var logger = loggers.CreateLogger(LogCategory);
        var body = await DeadlineRequestBody.ReadAsync<AccountAddressesDto>(context.Request, cancellationToken).ConfigureAwait(false);
        if (body?.ToDomain() is not { } addresses)
        {
            logger.AddressesAnswered("put", ChangeOutcome.Invalid);
            return ChangeResults.Failure(ChangeOutcome.Invalid);
        }

        var outcome = await settings.SaveAsync(addresses, cancellationToken).ConfigureAwait(false);
        logger.AddressesAnswered("put", outcome);
        return await outcome.ToResultAsync(sessions, context).ConfigureAwait(false);
    }
}
