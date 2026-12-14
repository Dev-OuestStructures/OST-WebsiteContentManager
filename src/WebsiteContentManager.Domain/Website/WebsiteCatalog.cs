namespace WebsiteContentManager.Domain.Website;

/// <summary>État du site : catégories disponibles et projets dans l'ordre d'affichage.</summary>
public sealed record WebsiteCatalog(
    IReadOnlyList<Category> Types,
    IReadOnlyList<Category> Materials,
    IReadOnlyList<WebProject> Projects);
