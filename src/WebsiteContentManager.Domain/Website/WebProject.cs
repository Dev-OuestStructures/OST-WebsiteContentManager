using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Domain.Website;

/// <summary>Projet présent sur le site (publié ou masqué).</summary>
/// <param name="Position">Rang dans la page Projets (0 = premier).</param>
/// <param name="AffaireCode">Affaire reliée ; null : projet saisi à la main
/// ou importé du site historique, pas encore rapproché.</param>
public sealed record WebProject(string Slug, int Position, AffaireCode? AffaireCode, string PageUrl, ProjectContent Content);
