using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WebsiteContentManager.Application.Catalog;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Application.Home;
using WebsiteContentManager.Application.Matching;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Desktop.ViewModels;
using WebsiteContentManager.Infrastructure;

namespace WebsiteContentManager.Desktop;

/// <summary>
/// Seul endroit où les implémentations concrètes sont choisies
/// (configuration, adaptateurs, cas d'utilisation, vues-modèles).
/// </summary>
internal static class CompositionRoot
{
    public static ServiceProvider Build(IUserInteraction userInteraction)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Local.json", optional: true)
            // Ex. : OSTWCM_Website__ApiToken
            .AddEnvironmentVariables("OSTWCM_")
            .Build();

        var services = new ServiceCollection();
        services.AddInfrastructure(configuration, UserFolder.Path);

        services.AddSingleton<CatalogLoader>();
        services.AddSingleton<WebsiteWatcher>();
        services.AddSingleton<ProjectPublisher>();
        services.AddSingleton<CarouselPublisher>();
        services.AddSingleton<MatchingService>();

        services.AddSingleton(userInteraction);
        services.AddSingleton(new Appearance(Appearance.DefaultFile));
        services.AddSingleton<ImagePreviewLoader>();
        services.AddSingleton<EditorFactory>();
        services.AddSingleton<SiteOrderViewModel>();
        services.AddSingleton<CatalogViewModel>();
        services.AddSingleton<CarouselViewModel>();
        services.AddSingleton<MatchingViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<MainWindowViewModel>();
        return services.BuildServiceProvider();
    }
}
