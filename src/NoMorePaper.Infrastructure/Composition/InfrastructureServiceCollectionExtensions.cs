using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using NoMorePaper.Application.Classification;
using NoMorePaper.Application.Contracts;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Application.Documents;
using NoMorePaper.Application.Editing;
using NoMorePaper.Application.Heartbeat;
using NoMorePaper.Application.Links;
using NoMorePaper.Application.Persistence;
using NoMorePaper.Application.Processing;
using NoMorePaper.Application.Search;
using NoMorePaper.Application.Trash;
using NoMorePaper.Infrastructure.Classification;
using NoMorePaper.Infrastructure.Deadlines;
using NoMorePaper.Infrastructure.Documents;
using NoMorePaper.Infrastructure.Editing;
using NoMorePaper.Infrastructure.Heartbeat;
using NoMorePaper.Infrastructure.Integration;
using NoMorePaper.Infrastructure.Links;
using NoMorePaper.Infrastructure.Persistence;
using NoMorePaper.Infrastructure.Processing;
using NoMorePaper.Infrastructure.Ocr;
using NoMorePaper.Infrastructure.Search;
using NoMorePaper.Infrastructure.Trash;

namespace NoMorePaper.Infrastructure.Composition;

/// <summary>Registers the Infrastructure implementations of the Application ports in the composition roots of Server and Worker.</summary>
public static class InfrastructureServiceCollectionExtensions
{
    /// <remarks>
    /// Configuration is read when the services are first resolved, not here, so hosts and test
    /// factories that add configuration sources after this call are still honoured.
    /// </remarks>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton(TimeProvider.System);
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(RequireConnectionString(configuration)));
        services.AddScoped<ISchemaMigrator, DatabaseMigrator>();
        services.AddScoped<IDatabaseProbe, DatabaseProbe>();
        services.AddScoped<IHeartbeatStore, HeartbeatStore>();
        services.AddScoped<IJobQueue, JobQueue>();
        services.AddSingleton<IDirectorySync>(OperatingSystem.IsLinux() ? new LibcDirectorySync() : new NoDirectorySync());
        services.AddSingleton<IDocumentStorage>(provider => new FileSystemDocumentStorage(
            DataPath(configuration),
            provider.GetRequiredService<IDirectorySync>(),
            provider.GetRequiredService<ILogger<FileSystemDocumentStorage>>()));
        services.AddScoped<IDocumentRepository, EfDocumentRepository>();
        services.AddScoped<IDocumentCounts, EfDocumentCounts>();
        services.AddScoped<IDocumentTextReader, EfDocumentTextReader>();
        services.AddScoped<ISearchIndex, PostgresSearchIndex>();
        services.AddScoped<IClassificationStore, ClassificationStore>();
        services.AddScoped<IDocumentFieldsStore, EfDocumentFieldsStore>();
        services.AddScoped<IDeadlineStore, EfDeadlineStore>();
        services.AddScoped<IContractStore, Contracts.EfContractStore>();
        services.AddScoped<Application.Cancellation.IAccountAddressStore, Cancellation.EfAccountAddressStore>();
        services.AddScoped<Application.Supply.Alerts.IAlertSettingsStore, Supply.Alerts.EfAlertSettingsStore>();
        services.AddSingleton<IAppLinks>(provider => new ConfiguredAppLinks(
            configuration[InfrastructureSettings.PublicUrlKey], provider.GetRequiredService<ILogger<ConfiguredAppLinks>>()));
        services.AddInputs();
        services.AddEditing(configuration);
        services.AddIntegrationStores();
        Calendar.CalendarRegistration.AddCalendar(services, configuration);
        Supply.Readings.ReadingRegistration.AddReadingStores(services);

        services.AddNoMorePaperDataProtection(configuration);

        return services;
    }

    // Scan editing and the trash (M4b): stores for both hosts; the page tools run only in the Worker,
    // whose image contains qpdf and poppler.
    private static void AddEditing(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ITrashStore, EfTrashStore>();
        services.AddScoped<IDocumentPages, EfDocumentPages>();
        services.AddScoped<IDocumentEdits, EfDocumentEdits>();
        services.AddSingleton<IEditPageStorage>(provider => new EditPageStorage(
            DataPath(configuration),
            provider.GetRequiredService<IDirectorySync>(),
            provider.GetRequiredService<ILogger<EditPageStorage>>()));
        services.TryAddSingleton<ExternalProcess>();
        services.AddSingleton<IPdfTool, QpdfTool>();
        services.AddSingleton<IPageAnalyzer, PopplerPageAnalyzer>();
    }

    private static string DataPath(IConfiguration configuration) =>
        configuration[InfrastructureSettings.DataPathKey] is { } path && !string.IsNullOrWhiteSpace(path)
            ? path
            : InfrastructureSettings.DefaultDataPath;

    private static string RequireConnectionString(IConfiguration configuration) =>
        configuration.GetConnectionString(InfrastructureSettings.ConnectionStringName) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException(
                $"Connection string '{InfrastructureSettings.ConnectionStringName}' is missing (env ConnectionStrings__{InfrastructureSettings.ConnectionStringName}).");
}
