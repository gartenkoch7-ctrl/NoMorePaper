using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Calendar;

namespace NoMorePaper.Infrastructure.Calendar;

/// <summary>
/// The iCloud calendar (M5, track B) for both hosts: the Server checks credentials when an account connects
/// and deletes events when it disconnects, the Worker syncs.
/// </summary>
public static class CalendarRegistration
{
    // A changed address of the service is picked up after this time.
    private static readonly TimeSpan s_connectionLifetime = TimeSpan.FromMinutes(5);

    /// <summary>A multistatus of a household's calendar is far smaller; a larger answer is refused.</summary>
    private const long MaxAnswerBytes = 16L * 1024 * 1024;

    /// <remarks>Configuration is read when the client is first resolved, like in <c>AddInfrastructure</c>.</remarks>
    public static IServiceCollection AddCalendar(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ICalendarStore, EfCalendarStore>();
        services.AddSingleton<ICalendarClient>(provider =>
        {
            var http = new HttpClient(new SocketsHttpHandler
            {
                PooledConnectionLifetime = s_connectionLifetime,

                // Redirects are followed by the client, which keeps the sign-in and checks the target.
                AllowAutoRedirect = false,
            })
            {
                Timeout = Timeout.InfiniteTimeSpan,
                MaxResponseContentBufferSize = MaxAnswerBytes,
            };
            return new CalDavClient(
                http, CalDavSettings.Read(configuration), provider.GetRequiredService<TimeProvider>(), provider.GetRequiredService<ILogger<CalDavClient>>());
        });
        return services;
    }
}
