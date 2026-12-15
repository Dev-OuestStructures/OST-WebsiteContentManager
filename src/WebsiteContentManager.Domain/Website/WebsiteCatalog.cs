namespace WebsiteContentManager.Domain.Website;

/// <summary>État du site : catégories disponibles et projets dans l'ordre d'affichage.</summary>
public sealed record WebsiteCatalog(
    IReadOnlyList<Category> Types,
    IReadOnlyList<Category> Materials,
    IReadOnlyList<WebProject> Projects)
{
    /// <summary>Empreinte du catalogue, annoncée par le site à chaque changement ; null : site trop ancien.</summary>
    public string? Version { get; init; }
}
