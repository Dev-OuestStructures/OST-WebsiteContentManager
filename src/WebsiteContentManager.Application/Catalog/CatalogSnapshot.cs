using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Catalog;

/// <summary>Catalogue chargé : affaires et projets du site, réunis ligne par ligne.</summary>
/// <param name="Warnings">Source indisponible (base ou site) : le reste reste utilisable.</param>
public sealed record CatalogSnapshot(
    IReadOnlyList<CatalogEntry> Entries,
    IReadOnlyList<Category> Types,
    IReadOnlyList<Category> Materials,
    IReadOnlyList<string> Warnings,
    TimeSpan LoadDuration)
{
    public bool IsWebsiteAvailable { get; init; } = true;
    public bool IsDatabaseAvailable { get; init; } = true;
}
