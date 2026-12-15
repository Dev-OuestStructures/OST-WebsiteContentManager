using WebsiteContentManager.Application.Abstractions;

namespace WebsiteContentManager.Application.Editing;

/// <summary>Formats d'image du site, en double résolution pour les écrans haute densité.</summary>
public static class ImageSizes
{
    /// <summary>Vignette de la page Projets (affichée en 327 × 271).</summary>
    public static readonly CropSize Thumbnail = new(654, 542);

    /// <summary>En-tête de la fiche projet (affichée en 1183 × 622).</summary>
    public static readonly CropSize Hero = new(2366, 1244);

    /// <summary>Diaporama de l'accueil : plus grand côté (recadré par le navigateur selon l'écran).</summary>
    public const int SlideMaxSide = 1920;

    /// <summary>Photos de la galerie : plus grand côté.</summary>
    public const int GalleryMaxSide = 2000;
}
