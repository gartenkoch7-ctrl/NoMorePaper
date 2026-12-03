using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Supply.Readings;
using NoMorePaper.Application.Supply.Readings.HomeAssistant;
using NoMorePaper.Infrastructure.HomeAssistant;

namespace NoMorePaper.Infrastructure.Supply.Readings;

/// <summary>The stores of the meter values and the Home Assistant client (M6 track C), for both hosts.</summary>
public static class ReadingRegistration
{
    /// <summary>Home Assistant answers within a second or two on a home network; longer is "unreachable".</summary>
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(15);

    // The list of all states of a big installation is a few megabytes; a larger answer is refused.
    private const long MaxAnswerBytes = 16L * 1024 * 1024;

    public static IServiceCollection AddReadingStores(this IServiceCollection services)
    {
        services.AddScoped<IReadingStore, EfReadingStore>();
        services.AddScoped<IHaSourceStore, EfHaSourceStore>();
        services.AddSingleton<IHaClient>(provider =>
        {
            // No redirects: the access token must reach only the address the person entered.
            var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
            {
                Timeout = s_timeout,
                MaxResponseContentBufferSize = MaxAnswerBytes,
            };
            return new ReadingHaClient(http, provider.GetRequiredService<ILogger<ReadingHaClient>>());
        });
        return services;
    }
}
