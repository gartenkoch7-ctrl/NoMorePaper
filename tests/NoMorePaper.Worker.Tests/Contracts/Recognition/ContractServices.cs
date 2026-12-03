using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Application.Contracts.Recognition;
using NoMorePaper.Infrastructure.Processing;

namespace NoMorePaper.Worker.Tests.Contracts.Recognition;

/// <summary>What the contract stage needs besides the runner (registered by <c>AddStageRunners</c>), like the Worker wires it.</summary>
internal static class ContractServices
{
    public static IServiceCollection AddContracts(this IServiceCollection services, IContractAssessor assessor)
    {
        services.AddSingleton(assessor);
        services.AddScoped<IContractRecognitionQueue, JobQueue>();
        return services;
    }
}
