using Microsoft.Extensions.DependencyInjection;

namespace NoMorePaper.Application.Contracts;

/// <summary>Registers the contract use cases (M6) in the composition roots; <see cref="IContractStore"/> comes from Infrastructure.</summary>
public static class ContractRegistration
{
    /// <summary>The use cases of the HTTP API (Server).</summary>
    public static IServiceCollection AddContracts(this IServiceCollection services)
    {
        services.AddScoped<IContractGuard, ContractGuard>();
        services.AddScoped<ListContracts>();
        services.AddScoped<GetContract>();
        services.AddScoped<CreateContract>();
        services.AddScoped<ChangeContract>();
        services.AddScoped<ChangeContractDocuments>();
        services.AddScoped<SetCancellationDeadline>();
        services.AddScoped<ReviewContractValues>();
        return services;
    }
}
