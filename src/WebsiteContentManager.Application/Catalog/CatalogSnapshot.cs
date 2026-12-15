using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Catalog;

/// <summary>Catalogue chargé : affaires et projets du site, réunis ligne par ligne.</summary>
public sealed record CatalogSnapshot(
    IReadOnlyList<CatalogEntry> Entries,
    IReadOnlyList<Category> Types,
    IReadOnlyList<Category> Materials,
    TimeSpan LoadDuration)
{
    /// <summary>Panne de la base ; null : elle a répondu.</summary>
    public string? DatabaseWarning { get; init; }
    /// <summary>Panne du site ; null : il a répondu.</summary>
    public string? WebsiteWarning { get; init; }
    /// <summary>Version du catalogue du site lue ; null : site indisponible ou trop ancien.</summary>
    public string? WebsiteVersion { get; init; }

    public bool IsWebsiteAvailable => WebsiteWarning is null;
    public bool IsDatabaseAvailable => DatabaseWarning is null;

    /// <summary>Source indisponible (base ou site) : le reste reste utilisable.</summary>
    public IReadOnlyList<string> Warnings => [.. new[] { DatabaseWarning, WebsiteWarning }.OfType<string>()];
}
