using NoMorePaper.Application.Calendar;

namespace NoMorePaper.Worker.Calendar;

/// <summary>The calendar sync of the Worker (M5, track B): its use cases and the service that runs them.</summary>
internal static class CalendarSyncRegistration
{
    /// <remarks>Client and store come from <c>AddInfrastructure</c>.</remarks>
    public static IServiceCollection AddCalendarSyncService(this IServiceCollection services)
    {
        services.AddCalendarSync();
        services.AddHostedService<CalendarSyncService>();
        return services;
    }
}
