using Microsoft.Extensions.DependencyInjection;

namespace NoMorePaper.Application.Supply.History;

/// <summary>Registers the history use case (M6 track D) in the Server's composition root.</summary>
public static class HistoryUseCases
{
    public static IServiceCollection AddHistory(this IServiceCollection services)
    {
        services.AddScoped<GetContractHistory>();
        return services;
    }
}
