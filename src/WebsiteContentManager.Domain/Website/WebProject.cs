using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Domain.Website;

/// <summary>Projet présent sur le site (publié ou masqué).</summary>
/// <param name="Position">Rang dans la page Projets (0 = premier).</param>
/// <param name="AffaireCode">Affaire reliée ; null : projet saisi à la main
/// ou importé du site historique, pas encore rapproché.</param>
public sealed record WebProject(string Slug, int Position, AffaireCode? AffaireCode, string PageUrl, ProjectContent Content)
{
    /// <summary>Identifiant donné par le site : stable même si l'adresse (slug) change. 0 : inconnu.</summary>
    public int Id { get; init; }

    /// <summary>Aperçu de la fiche, même masquée (compte administrateur du site) ; null : site trop ancien.</summary>
    public string? PreviewUrl { get; init; }

    /// <summary>Adresse de la fiche, relative au site (« /projet/feval-rennes-35/ »).</summary>
    public string Path => new Uri(PageUrl).AbsolutePath;

    /// <summary>Même projet, même renommé ou relié à une affaire entre-temps.</summary>
    public bool IsSameProjectAs(WebProject other) => Id > 0 && other.Id > 0 ? Id == other.Id : Slug == other.Slug;
}
