using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Abstractions;

/// <summary>Échanges avec le site (API de contenu /api/v1).</summary>
public interface IWebsiteGateway
{
    Task<WebsiteCatalog> GetCatalogAsync(CancellationToken cancellationToken);

    /// <summary>Nouveau projet, placé à <paramref name="position"/> (0 = en tête de la page Projets).</summary>
    Task<WebProject> CreateProjectAsync(ProjectContent content, AffaireCode? affaireCode, int position, CancellationToken cancellationToken);

    Task<WebProject> UpdateProjectAsync(string slug, ProjectContent content, CancellationToken cancellationToken);

    /// <summary>Relie un projet à une affaire (null : délie).</summary>
    Task<WebProject> LinkAffaireAsync(string slug, AffaireCode? affaireCode, CancellationToken cancellationToken);

    /// <summary>
    /// Enregistre l'ordre de la page Projets (listes complètes). Refusé par le site
    /// si son ordre n'est plus <paramref name="previousSlugs"/> (modifié par quelqu'un d'autre).
    /// </summary>
    Task ReorderProjectsAsync(IReadOnlyList<string> slugs, IReadOnlyList<string> previousSlugs, CancellationToken cancellationToken);

    /// <summary>Envoie une image prête à l'emploi (JPEG) ; elle sera référencée par l'enregistrement qui suit.</summary>
    Task<ImageRef> UploadImageAsync(byte[] jpeg, CancellationToken cancellationToken);

    /// <summary>Supprime une image envoyée mais finalement inutilisée.</summary>
    Task DiscardImageAsync(ImageRef image, CancellationToken cancellationToken);

    Task<byte[]> DownloadImageAsync(ImageRef image, CancellationToken cancellationToken);
}
