using NoMorePaper.Application.Supply.Readings;

namespace NoMorePaper.Worker.Supply.Readings;

/// <summary>The Home Assistant fetch of the Worker (M6 track C): its use cases and the service that runs them.</summary>
internal static class HaReadingPollerRegistration
{
    /// <remarks>Stores and client come from <c>AddInfrastructure</c>.</remarks>
    public static IServiceCollection AddHaReadingPoller(this IServiceCollection services)
    {
        services.AddReadingPoller();
        services.AddHostedService<HaReadingPoller>();
        return services;
    }
}
