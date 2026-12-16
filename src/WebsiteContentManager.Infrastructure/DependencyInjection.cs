using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Infrastructure.Database;
using WebsiteContentManager.Infrastructure.Images;
using WebsiteContentManager.Infrastructure.Website;

namespace WebsiteContentManager.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Branche les adaptateurs (base, site, NAS, images) sur les interfaces de l'application.</summary>
    /// <param name="userFolder">Réglages de l'utilisateur sur ce poste.</param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, string userFolder)
    {
        var website = configuration.GetSection(WebsiteOptions.SectionName).Get<WebsiteOptions>() ?? new WebsiteOptions();
        services.AddSingleton(configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions());
        services.AddSingleton(website);
        services.AddSingleton(new ApiKeyStore(website, Path.Combine(userFolder, "cle-api.dat")));
        services.AddSingleton(configuration.GetSection(PhotoOptions.SectionName).Get<PhotoOptions>() ?? new PhotoOptions());

        services.AddSingleton<ReadOnlyConnectionFactory>();
        services.AddSingleton<IAffaireReader, MySqlAffaireReader>();
        services.AddHttpClient<WebsiteApi>(http => http.Timeout = TimeSpan.FromMinutes(2));
        services.AddTransient<IWebsiteGateway, WebsiteApiClient>();
        services.AddTransient<IHomeCarouselGateway, HomeCarouselClient>();
        services.AddTransient<IWebsiteKey, WebsiteKey>();
        // Connexion gardée ouverte : le client surveille lui-même le silence du site.
        services.AddHttpClient<IWebsiteEvents, WebsiteEventClient>(http => http.Timeout = Timeout.InfiniteTimeSpan);
        services.AddSingleton<IPhotoLibrary, NasPhotoLibrary>();
        services.AddSingleton<IImageProcessor, SkiaImageProcessor>();
        services.AddTransient<IImageReader, DraftImageReader>();
        return services;
    }
}
