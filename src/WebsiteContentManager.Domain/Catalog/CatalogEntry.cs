using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Domain.Catalog;

/// <summary>
/// Ligne du catalogue : une affaire de la base, son projet sur le site, ou
/// les deux quand ils sont reliés. Au moins l'un des deux est présent.
/// </summary>
public sealed record CatalogEntry
{
    public CatalogEntry(Affaire? affaire, WebProject? project)
    {
        if (affaire is null && project is null)
        {
            throw new ArgumentException("Une ligne du catalogue a une affaire, un projet, ou les deux.");
        }

        Affaire = affaire;
        Project = project;
    }

    public Affaire? Affaire { get; }
    public WebProject? Project { get; }

    /// <summary>Identifiant stable : numéro d'affaire, sinon slug du projet.</summary>
    public string Key => Affaire?.Code.Value ?? $"site:{Project!.Slug}";

    public string DisplayName => Affaire?.DisplayName ?? Project!.Content.Title;

    public string? WebTitle => Project?.Content.Title;

    public int Year => Project?.Content.Year ?? Affaire!.Year;

    public WebStatus Status => Project switch
    {
        null => WebStatus.Absent,
        { Content.Published: true } => WebStatus.Online,
        _ => WebStatus.Hidden,
    };

    /// <summary>Projet présent sur le site sans affaire reliée.</summary>
    public bool IsUnlinkedProject => Affaire is null;

    public PresentabilityFacts Facts => Project is { } project
        ? new PresentabilityFacts(
            HasTitle: !string.IsNullOrWhiteSpace(project.Content.Title),
            ImageCount: project.Content.ImageCount,
            HasDescription: !string.IsNullOrWhiteSpace(project.Content.Description),
            PartnerCount: project.Content.PartnerCount,
            HasLocation: project.Content.Location is not null)
        : new PresentabilityFacts(
            HasTitle: Affaire!.LegacyContent?.HasTitle == true,
            ImageCount: 0,
            HasDescription: !string.IsNullOrWhiteSpace(Affaire.LegacyContent?.Description),
            PartnerCount: Affaire.LegacyContent?.VisiblePartnerIds.Count ?? 0,
            HasLocation: Affaire.Location is not null);

    public PresentabilityLevel Rating => Presentability.Evaluate(Facts);

    public CatalogEntry WithProject(WebProject? project) => new(Affaire, project);
}
