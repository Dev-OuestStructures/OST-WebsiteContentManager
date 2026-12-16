using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Lien vers la fiche d'un projet : sa page publique, ou son aperçu s'il est masqué.</summary>
public sealed record PageLink(string Url, string Label, string Details)
{
    /// <summary>Null : aucune page à ouvrir (pas sur le site, ou masqué sur un site sans aperçu).</summary>
    public static PageLink? For(WebProject? project) => project switch
    {
        { Content.Published: true } => new PageLink(project.PageUrl, "Voir sur le site", "Ouvrir la page publique"),
        { PreviewUrl: { } url } => new PageLink(
            url, "Aperçu", "Projet masqué : la page n'est visible qu'avec un compte administrateur du site"),
        _ => null,
    };
}
