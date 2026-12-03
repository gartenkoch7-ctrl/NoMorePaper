using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Application.Integration;

namespace NoMorePaper.Infrastructure.Integration;

/// <summary>Registers the stores of API tokens and the integration API.</summary>
internal static class IntegrationStoreRegistration
{
    public static IServiceCollection AddIntegrationStores(this IServiceCollection services)
    {
        services.AddScoped<IApiTokenStore, EfApiTokenStore>();
        services.AddScoped<IIntegrationQueries, EfIntegrationQueries>();
        return services;
    }
}
