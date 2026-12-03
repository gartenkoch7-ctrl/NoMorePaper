using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NoMorePaper.Application.Supply.Readings.HomeAssistant;

namespace NoMorePaper.Application.Supply.Readings;

/// <summary>Registers the use cases of the meter values (M6 track C); their stores and the Home Assistant client come from Infrastructure.</summary>
public static class ReadingUseCases
{
    /// <summary>Storing, listing and the photo proposal for the HTTP API (Server).</summary>
    public static IServiceCollection AddReadings(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<RecordReading>();
        services.AddScoped<GetContractReadings>();
        services.AddScoped<ProposeReadingFromPhoto>();
        services.TryAddScoped<HaSourceSecrets>();
        services.AddScoped<GetHaSource>();
        services.AddScoped<SaveHaSource>();
        services.AddScoped<DisconnectHaSource>();
        services.AddScoped<SetHaMapping>();
        services.AddScoped<TestHaSource>();
        return services;
    }

    /// <summary>The daily fetch of meter values from Home Assistant (Worker).</summary>
    public static IServiceCollection AddReadingPoller(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<HaSourceSecrets>();
        services.AddScoped<RecordReading>();
        services.AddScoped<PollHaReadings>();
        return services;
    }
}
