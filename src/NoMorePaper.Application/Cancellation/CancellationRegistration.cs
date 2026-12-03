using Microsoft.Extensions.DependencyInjection;

namespace NoMorePaper.Application.Cancellation;

/// <summary>Registers the cancellation letter and address use cases (M6 track E); <see cref="IAccountAddressStore"/> comes from Infrastructure.</summary>
public static class CancellationRegistration
{
    public static IServiceCollection AddCancellation(this IServiceCollection services)
    {
        services.AddScoped<CancellationLetters>();
        services.AddScoped<AccountAddressSettings>();
        return services;
    }
}
