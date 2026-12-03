using Microsoft.AspNetCore.Authentication;
using NoMorePaper.Application.Integration;

namespace NoMorePaper.Server.Integration;

/// <summary>
/// API tokens in the Server (ADR-0028): a second authentication scheme with its own policy, used only by the
/// group <c>/api/v1</c>. The default scheme and the default policy stay the cookie, so every other route ignores
/// a token; the token management itself is behind the cookie.
/// </summary>
internal static class ApiTokenRegistration
{
    public const string Scheme = "ApiToken";

    /// <summary>The policy of <c>/api/v1</c>: authenticated by <see cref="Scheme"/> alone, a cookie does not count.</summary>
    public const string ReadPolicy = "ApiRead";

    /// <summary>The policy of <c>POST /api/v1/readings</c>: a token with the scope "write readings" alone (ADR-0029).</summary>
    public const string WritePolicy = "ApiWrite";

    public static IServiceCollection AddApiTokens(this IServiceCollection services)
    {
        // Without a scheme name, so the default scheme (cookie) stays as AddServerAccounts set it.
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, ApiTokenAuthenticationHandler>(Scheme, configureOptions: null);
        services.AddAuthorizationBuilder()
            .AddPolicy(ReadPolicy, policy => policy.AddAuthenticationSchemes(Scheme).RequireAuthenticatedUser()
                .RequireClaim(ApiTokenClaims.Scope, nameof(ApiTokenScope.Read)))
            .AddPolicy(WritePolicy, policy => policy.AddAuthenticationSchemes(Scheme).RequireAuthenticatedUser()
                .RequireClaim(ApiTokenClaims.Scope, nameof(ApiTokenScope.WriteReadings)));
        return services;
    }

    /// <summary>The token management under the cookie group <paramref name="api"/>, and the token API <c>/api/v1</c> beside it.</summary>
    public static void MapApiTokens(this IEndpointRouteBuilder app, RouteGroupBuilder api)
    {
        api.MapApiTokenEndpoints();
        app.MapIntegrationEndpointsV1();
    }
}
