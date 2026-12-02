using Microsoft.Extensions.DependencyInjection;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Infrastructure.Processing;

namespace NoMorePaper.Worker.Tests.Deadlines;

/// <summary>What the deadline stage needs besides the runner (registered by <c>AddStageRunners</c>), like the Worker wires it.</summary>
internal static class DeadlineServices
{
    public static IServiceCollection AddDeadlines(this IServiceCollection services, IDeadlineAssessor assessor)
    {
        services.AddSingleton(assessor);
        services.AddScoped<IDeadlineQueue, JobQueue>();
        return services;
    }
}
