using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Domain.Catalog;

/// <summary>
/// Ligne du catalogue : une affaire de la base, son projet sur le site, ou
/// les deux quand ils sont reliés. Aucun des deux seulement pour un projet en
/// cours de création sans affaire (<see cref="ForNewProject"/>).
/// </summary>
public sealed record CatalogEntry
{
    private readonly string? newProjectKey;
    private readonly int newProjectYear;

    public CatalogEntry(Affaire? affaire, WebProject? project)
    {
        if (affaire is null && project is null)
        {
            throw new ArgumentException("Une ligne du catalogue a une affaire, un projet, ou les deux.");
        }

        Affaire = affaire;
        Project = project;
    }

    private CatalogEntry(int year)
    {
        newProjectKey = $"nouveau:{Guid.NewGuid():N}";
        newProjectYear = year;
    }

    /// <summary>Projet sans affaire, pas encore enregistré sur le site.</summary>
    public static CatalogEntry ForNewProject(int year) => new(year);

    public Affaire? Affaire { get; }
    public WebProject? Project { get; }

    /// <summary>Projet sans affaire en cours de création.</summary>
    public bool IsNewProject => newProjectKey is not null;

    /// <summary>
    /// Identifiant stable et unique : affaire dans la base, sinon slug du projet.
    /// Jamais le numéro d'affaire : la base contient des numéros en double.
    /// </summary>
    public string Key => newProjectKey
        ?? (Affaire is { } affaire ? $"{affaire.Kind}:{affaire.DatabaseId}" : $"site:{Project!.Slug}");

    public string DisplayName => Affaire?.DisplayName ?? Project?.Content.Title ?? "Nouveau projet";

    public string? WebTitle => Project?.Content.Title;

    public int Year => Project?.Content.Year ?? Affaire?.Year ?? newProjectYear;

    public WebStatus Status => Project switch
    {
        null => WebStatus.Absent,
        { Content.Published: true } => WebStatus.Online,
        _ => WebStatus.Hidden,
    };

    /// <summary>Projet présent sur le site sans affaire reliée.</summary>
    public bool IsUnlinkedProject => Affaire is null && Project is not null;

    public PresentabilityFacts Facts => Project is { } project
        ? new PresentabilityFacts(
            HasTitle: !string.IsNullOrWhiteSpace(project.Content.Title),
            ImageCount: project.Content.ImageCount,
            HasDescription: !string.IsNullOrWhiteSpace(project.Content.Description),
            PartnerCount: project.Content.PartnerCount,
            HasLocation: project.Content.Location is not null)
        : new PresentabilityFacts(
            HasTitle: Affaire?.LegacyContent?.HasTitle == true,
            ImageCount: 0,
            HasDescription: !string.IsNullOrWhiteSpace(Affaire?.LegacyContent?.Description),
            PartnerCount: Affaire?.LegacyContent?.VisiblePartnerIds.Count ?? 0,
            HasLocation: Affaire?.Location is not null);

    public PresentabilityLevel Rating => Presentability.Evaluate(Facts);

    /// <summary>
    /// Retrouve une ligne dans un catalogue plus récent : d'abord par son projet,
    /// qui a pu être renommé ou relié à une affaire, sinon par son affaire.
    /// </summary>
    public static CatalogEntry? FindSame(IEnumerable<CatalogEntry> entries, CatalogEntry entry)
    {
        CatalogEntry? sameKey = null;
        CatalogEntry? sameProject = null;
        foreach (var candidate in entries)
        {
            var isSameKey = candidate.Key == entry.Key;
            if (entry.Project is { } project && candidate.Project?.IsSameProjectAs(project) == true)
            {
                if (isSameKey)
                {
                    return candidate;
                }

                // Deux affaires de même numéro partagent leur projet : la bonne peut venir ensuite.
                sameProject ??= candidate;
            }

            if (isSameKey)
            {
                sameKey = candidate;
            }
        }

        // Même adresse mais autre projet (supprimé puis recréé) : ce n'est pas la même ligne.
        return sameProject ?? (entry.IsUnlinkedProject ? null : sameKey);
    }

    public CatalogEntry WithProject(WebProject? project) => new(Affaire, project);
}
