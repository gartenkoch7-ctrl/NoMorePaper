using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace NoMorePaper.Application.Integration;

/// <summary>Registers the use cases of API tokens and the integration API (Server); the stores come from Infrastructure.</summary>
public static class IntegrationRegistration
{
    public static IServiceCollection AddIntegration(this IServiceCollection services)
    {
        services.TryAddSingleton<IApiTokenGenerator, RandomApiTokenGenerator>();
        services.AddScoped<CreateApiToken>();
        services.AddScoped<ListApiTokens>();
        services.AddScoped<RevokeApiToken>();
        services.AddScoped<ResolveApiToken>();
        services.AddScoped<GetIntegrationSummary>();
        services.AddScoped<ListIntegrationDeadlines>();
        return services;
    }
}
