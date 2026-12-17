using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Domain.Catalog;

public static class CatalogEntryExtensions
{
    /// <summary>
    /// Projets du site, chacun une seule fois : un projet relié à un numéro
    /// d'affaire en double dans la base apparaît sur deux lignes.
    /// </summary>
    public static IEnumerable<WebProject> DistinctProjects(this IEnumerable<CatalogEntry> entries) =>
        entries.Select(entry => entry.Project).OfType<WebProject>().DistinctBy(project => project.Slug);
}
