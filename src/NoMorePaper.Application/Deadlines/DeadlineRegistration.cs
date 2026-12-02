using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Application.Processing;

namespace NoMorePaper.Application.Deadlines;

/// <summary>Registers the deadlines (M5) in the composition roots; their ports come from Infrastructure.</summary>
public static class DeadlineRegistration
{
    /// <summary>The use cases of the HTTP API (Server); they need <see cref="IDeadlineStore"/> from Infrastructure.</summary>
    public static IServiceCollection AddDeadlines(this IServiceCollection services)
    {
        services.AddScoped<ListDeadlines>();
        services.AddScoped<GetUpcomingDeadlines>();
        services.AddScoped<ListDocumentDeadlines>();
        services.AddScoped<ChangeDeadline>();
        services.AddScoped<AddDeadline>();
        services.AddScoped<GetDeadlineSettings>();
        services.AddScoped<ChangeDeadlineSettings>();
        return services;
    }

    /// <summary>
    /// The <see cref="JobStage.Deadlines"/> stage and its backlog (Worker). Need <see cref="IDeadlineAssessor"/> and
    /// <see cref="IDeadlineQueue"/>, which the Worker's recognition registers.
    /// </summary>
    public static IServiceCollection AddDeadlineStage(this IServiceCollection services)
    {
        services.AddKeyedScoped<IStageRunner, DeadlineStageRunner>(JobStage.Deadlines);
        services.AddScoped<EnqueueDeadlineBacklog>();
        return services;
    }
}
