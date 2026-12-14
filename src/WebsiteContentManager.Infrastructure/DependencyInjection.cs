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
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions());
        services.AddSingleton(configuration.GetSection(WebsiteOptions.SectionName).Get<WebsiteOptions>() ?? new WebsiteOptions());
        services.AddSingleton(configuration.GetSection(PhotoOptions.SectionName).Get<PhotoOptions>() ?? new PhotoOptions());

        services.AddSingleton<ReadOnlyConnectionFactory>();
        services.AddSingleton<IAffaireReader, MySqlAffaireReader>();
        services.AddHttpClient<IWebsiteGateway, WebsiteApiClient>(http => http.Timeout = TimeSpan.FromMinutes(2));
        services.AddSingleton<IPhotoLibrary, NasPhotoLibrary>();
        services.AddSingleton<IImageProcessor, SkiaImageProcessor>();
        services.AddTransient<IImageReader, DraftImageReader>();
        return services;
    }
}
