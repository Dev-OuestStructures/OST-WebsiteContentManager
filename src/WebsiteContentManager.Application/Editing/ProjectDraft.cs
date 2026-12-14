using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Catalog;

namespace WebsiteContentManager.Application.Editing;

/// <summary>
/// Contenu en cours de modification, avant publication. Les images peuvent
/// encore être des fichiers locaux.
/// </summary>
public sealed record ProjectDraft
{
    public required string Title { get; init; }
    public required int Year { get; init; }
    public bool InProgress { get; init; }
    public bool Published { get; init; } = true;
    public string Mission { get; init; } = string.Empty;
    public string Cost { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    /// <summary>Photos de la fiche, dans l'ordre d'affichage.</summary>
    public IReadOnlyList<DraftImage> Gallery { get; init; } = [];
    /// <summary>Image principale (vignette et en-tête) ; null : garder celle du site.</summary>
    public DraftImage? Cover { get; init; }
    public IReadOnlySet<string> Types { get; init; } = new HashSet<string>();
    public IReadOnlySet<string> Materials { get; init; } = new HashSet<string>();
    public IReadOnlyList<PartnerChoice> Partners { get; init; } = [];
    public GeoPoint? Location { get; init; }

    public IEnumerable<string> SelectedPartners(PartnerRole role) =>
        Partners.Where(p => p.Selected && p.Role == role).Select(p => p.Name);

    /// <summary>Note de présentation si le brouillon était publié tel quel.</summary>
    public PresentabilityFacts Facts(bool hasCurrentCover) => new(
        HasTitle: !string.IsNullOrWhiteSpace(Title),
        ImageCount: Gallery.Count > 0 ? Gallery.Count : (Cover is not null || hasCurrentCover ? 1 : 0),
        HasDescription: !string.IsNullOrWhiteSpace(Description),
        PartnerCount: Partners.Count(p => p.Selected),
        HasLocation: Location is not null);
}
