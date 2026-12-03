using NoMorePaper.Application.Integration;
using NoMorePaper.Contracts.Accounts;
using NoMorePaper.Server.Accounts;

namespace NoMorePaper.Server.Integration;

/// <summary>
/// The signed-in account's API tokens, behind the cookie (ADR-0028): <c>GET /api/account/api-tokens</c> lists them
/// without the tokens, <c>POST</c> creates one and returns it this once (<c>Cache-Control: no-store</c>),
/// <c>DELETE /api/account/api-tokens/{id}</c> revokes one. A refused name is a validation problem on <c>name</c>:
/// 400 <c>invalid</c>; with <see cref="ApiTokenRules.MaxPerAccount"/> tokens already, 409 <c>limit</c>.
/// </summary>
internal static class ApiTokenEndpoints
{
    public const string NameField = "name";

    public static RouteGroupBuilder MapApiTokenEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/account/api-tokens", ListAsync);
        api.MapPost("/account/api-tokens", CreateAsync);
        api.MapDelete("/account/api-tokens/{id:guid}", RevokeAsync);
        return api;
    }

    private static async Task<IResult> ListAsync(ListApiTokens list, CancellationToken cancellationToken)
    {
        var tokens = await list.ListAsync(cancellationToken).ConfigureAwait(false);
        return TypedResults.Ok<IReadOnlyList<ApiTokenDto>>([.. tokens.Select(token => token.ToDto())]);
    }

    private static async Task<IResult> CreateAsync(
        ApiTokenCreateDto? body, CreateApiToken create, AccountSessions sessions, HttpContext context, CancellationToken cancellationToken)
    {
        var created = await create.CreateAsync(body?.Name, body?.IncludePrivate ?? false, cancellationToken, (ApiTokenScope)(body?.Scope ?? ApiTokenScopeDto.Read)).ConfigureAwait(false);
        switch (created.Outcome)
        {
            case ApiTokenOutcome.Done when created.Token is { } token && created.Secret is { } secret:
                // The only answer that carries the token: no cache along the way may keep it.
                context.Response.Headers.CacheControl = "no-store";
                return TypedResults.Ok(new ApiTokenCreatedDto(token.ToDto(), secret));
            case ApiTokenOutcome.AccountGone:
                return await sessions.EndRemovedAsync(context).ConfigureAwait(false);
            case ApiTokenOutcome.LimitReached:
                return Refused("limit", StatusCodes.Status409Conflict);
            default:
                return Refused("invalid", StatusCodes.Status400BadRequest);
        }
    }

    private static async Task<IResult> RevokeAsync(
        Guid id, RevokeApiToken revoke, AccountSessions sessions, HttpContext context, CancellationToken cancellationToken) =>
        await revoke.RevokeAsync(id, cancellationToken).ConfigureAwait(false) switch
        {
            ApiTokenOutcome.Done => Results.NoContent(),
            ApiTokenOutcome.AccountGone => await sessions.EndRemovedAsync(context).ConfigureAwait(false),
            _ => AccountResponses.NotFound(),
        };

    private static IResult Refused(string word, int status) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [NameField] = [word] }, statusCode: status);
}
