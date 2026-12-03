using Microsoft.Extensions.DependencyInjection;

namespace NoMorePaper.Application.Supply.Alerts;

public static class AlertsRegistration
{
    public static IServiceCollection AddAlerts(this IServiceCollection services)
    {
        services.AddScoped<AccountAlertSettings>();
        services.AddScoped<GetContractAlerts>();
        services.AddScoped<ListIntegrationContracts>();
        return services;
    }
}
