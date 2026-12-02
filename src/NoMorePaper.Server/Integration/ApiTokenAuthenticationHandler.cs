using System.Diagnostics.Metrics;
using System.Net.Http.Headers;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using NoMorePaper.Application.Integration;
using NoMorePaper.Server.Telemetry;

namespace NoMorePaper.Server.Integration;

/// <summary>
/// The authentication scheme <see cref="ApiTokenRegistration.Scheme"/> (ADR-0028): <c>Authorization: Bearer nmp_…</c>.
/// Only the policy <see cref="ApiTokenRegistration.ReadPolicy"/> of <c>/api/v1</c> asks it; every other route
/// authenticates by cookie alone, so a token opens nothing else. A refusal is counted and logged by reason, never
/// with the token.
/// </summary>
internal sealed class ApiTokenAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory loggerFactory, UrlEncoder encoder, ResolveApiToken resolve)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggerFactory, encoder)
{
    private const string BearerScheme = "Bearer";

    private static readonly Counter<long> s_rejected = ServerTelemetry.Meter.CreateCounter<long>(
        "nomorepaper.api_tokens.rejected", description: "Requests to the integration API refused, by reason");

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization;
        if (StringValues.IsNullOrEmpty(header))
        {
            // A browser or a forgotten setting, not an attack: counted, but not worth a warning.
            Count("missing");
            Logger.ApiKeyMissing();
            return AuthenticateResult.NoResult();
        }

        if (Presented(header) is not { } token)
        {
            return Reject("other-scheme");
        }

        if (!ApiTokenSecret.IsWellFormed(token))
        {
            return Reject("malformed");
        }

        if (await resolve.ResolveAsync(token, Context.RequestAborted).ConfigureAwait(false) is not { } identity)
        {
            return Reject("unknown");
        }

        Logger.ApiKeyAccepted(identity.AccountId, identity.TokenId);
        return AuthenticateResult.Success(new AuthenticationTicket(ApiTokenClaims.CreatePrincipal(identity), Scheme.Name));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        // RFC 6750: a presented token that was refused is named as such; without one the bare scheme is enough.
        var refused = (await HandleAuthenticateOnceSafeAsync().ConfigureAwait(false)).Failure is not null;
        Response.Headers.WWWAuthenticate = refused ? $"{BearerScheme} error=\"invalid_token\"" : BearerScheme;
        await Results.Problem(title: "A valid API key is required.", statusCode: StatusCodes.Status401Unauthorized)
            .ExecuteAsync(Context).ConfigureAwait(false);
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties) =>
        Results.Problem(title: "Not allowed.", statusCode: StatusCodes.Status403Forbidden).ExecuteAsync(Context);

    // The token of a single "Bearer" header; null when the header says something else.
    private static string? Presented(StringValues header) =>
        header.Count == 1
        && AuthenticationHeaderValue.TryParse(header[0], out var value)
        && string.Equals(value.Scheme, BearerScheme, StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrEmpty(value.Parameter)
            ? value.Parameter
            : null;

    private AuthenticateResult Reject(string reason)
    {
        Count(reason);
        Logger.ApiKeyRejected(reason);
        return AuthenticateResult.Fail("Invalid API key.");
    }

    private static void Count(string reason) =>
        s_rejected.Add(1, new KeyValuePair<string, object?>("nomorepaper.api_tokens.reason", reason));
}
