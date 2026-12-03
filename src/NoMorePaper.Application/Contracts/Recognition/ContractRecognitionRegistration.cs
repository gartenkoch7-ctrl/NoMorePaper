using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Application.Processing;

namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>Registers the contract stage (M6) in the Worker; its ports come from Infrastructure.</summary>
public static class ContractRecognitionRegistration
{
    /// <summary>
    /// The <see cref="JobStage.Contracts"/> stage. Needs <see cref="IContractAssessor"/> and
    /// <see cref="IContractRecognitionQueue"/>, which the Worker's recognition registers.
    /// </summary>
    public static IServiceCollection AddContractStage(this IServiceCollection services)
    {
        services.AddKeyedScoped<IStageRunner, ContractsStageRunner>(JobStage.Contracts);
        return services;
    }
}
