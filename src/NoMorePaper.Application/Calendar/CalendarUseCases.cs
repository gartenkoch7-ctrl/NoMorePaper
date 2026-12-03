using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace NoMorePaper.Application.Calendar;

/// <summary>Registers the use cases of the iCloud calendar (M5, track B); client and store come from Infrastructure.</summary>
public static class CalendarUseCases
{
    /// <summary>The sync (Worker).</summary>
    public static IServiceCollection AddCalendarSync(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<CalendarSecrets>();
        services.AddScoped<SyncCalendar>();
        services.AddScoped<SyncAllCalendars>();
        return services;
    }
}
