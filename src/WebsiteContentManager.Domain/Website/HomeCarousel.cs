namespace WebsiteContentManager.Domain.Website;

/// <summary>Diapositive de la page d'accueil : grande photo, titre et lien « En savoir plus ».</summary>
/// <param name="Path">Page ouverte au clic, relative au site (« /projet/feval-rennes-35/ »).</param>
public sealed record HomeSlide(string Title, string Path, ImageRef Image);

/// <summary>Diaporama de la page d'accueil, dans l'ordre d'affichage.</summary>
/// <param name="IsVisible">Affiché sur l'accueil ; sinon gardé de côté.</param>
/// <param name="MaxSlides">Limite fixée par le site.</param>
/// <param name="Version">Empreinte annoncée par le site à chaque changement.</param>
/// <param name="PageUrl">Adresse de la page d'accueil.</param>
public sealed record HomeCarousel(bool IsVisible, IReadOnlyList<HomeSlide> Slides, int MaxSlides, string Version, string PageUrl);
