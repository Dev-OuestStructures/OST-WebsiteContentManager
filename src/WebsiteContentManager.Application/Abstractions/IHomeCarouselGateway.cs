using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Abstractions;

/// <summary>Échanges avec le site pour le diaporama de l'accueil (API de contenu /api/v1/accueil).</summary>
public interface IHomeCarouselGateway
{
    Task<HomeCarousel> GetCarouselAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Remplace le diaporama. Refusé par le site s'il n'en est plus à
    /// <paramref name="previousVersion"/> (modifié par quelqu'un d'autre).
    /// </summary>
    Task<HomeCarousel> SaveCarouselAsync(bool isVisible, IReadOnlyList<HomeSlide> slides, string previousVersion, CancellationToken cancellationToken);

    /// <summary>Envoie une photo prête à l'emploi (JPEG) ; elle sera utilisée par l'enregistrement qui suit.</summary>
    Task<ImageRef> UploadSlideImageAsync(byte[] jpeg, CancellationToken cancellationToken);

    /// <summary>Supprime une photo envoyée mais finalement inutilisée.</summary>
    Task DiscardSlideImageAsync(ImageRef image, CancellationToken cancellationToken);
}
