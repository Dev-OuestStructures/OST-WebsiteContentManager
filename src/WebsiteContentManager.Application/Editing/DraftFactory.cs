using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Editing;

/// <summary>
/// Brouillon de départ d'une ligne du catalogue : le contenu du site s'il
/// existe, sinon une proposition construite à partir de l'affaire et de ce
/// qui avait été saisi dans OST-Gestion ; vide pour un projet sans affaire.
/// </summary>
public static class DraftFactory
{
    public static ProjectDraft Create(CatalogEntry entry) => entry switch
    {
        { Project: { } project } => FromProject(project.Content, entry.Affaire),
        { Affaire: { } affaire } => FromAffaire(affaire),
        // Même point de départ que « Nouveau projet » dans l'administration du site.
        _ => new ProjectDraft { Title = string.Empty, Year = entry.Year, InProgress = true },
    };

    private static ProjectDraft FromProject(ProjectContent content, Affaire? affaire) => new()
    {
        Title = content.Title,
        Year = content.Year,
        InProgress = content.InProgress,
        Published = content.Published,
        Mission = content.Mission ?? string.Empty,
        Cost = content.Cost ?? string.Empty,
        Description = content.Description,
        Gallery = content.Gallery.Select(image => (DraftImage)new DraftImage.Online(image)).ToList(),
        Cover = null,
        Types = content.Types.ToHashSet(),
        Materials = content.Materials.ToHashSet(),
        Partners = MergePartners(content, affaire),
        Location = content.Location ?? affaire?.Location,
    };

    private static ProjectDraft FromAffaire(Affaire affaire)
    {
        var legacy = affaire.LegacyContent;
        return new ProjectDraft
        {
            Title = affaire.SuggestedWebTitle,
            Year = affaire.Year,
            InProgress = affaire.IsWorkInProgress,
            Published = true,
            Mission = string.IsNullOrWhiteSpace(legacy?.Mission) ? affaire.DefaultMission : legacy.Mission.Trim(),
            Cost = CostFormatter.Format(affaire.Cost),
            Description = legacy?.Description?.Trim() ?? string.Empty,
            Partners = affaire.Partners
                .Where(partner => partner.AllowedOnWebsite)
                .Select(partner => new PartnerChoice(
                    partner.Name,
                    partner.Role,
                    Selected: legacy is null ? partner.IsMain : legacy.VisiblePartnerIds.Contains(partner.Id),
                    FromDatabase: true))
                .ToList(),
            Location = affaire.Location,
        };
    }

    /// <summary>
    /// Partenaires déjà affichés sur le site (cochés), complétés par les
    /// sociétés de l'affaire autorisées sur le web (décochées).
    /// </summary>
    private static List<PartnerChoice> MergePartners(ProjectContent content, Affaire? affaire)
    {
        var choices = new List<PartnerChoice>();
        var shown = new HashSet<(string, PartnerRole)>();
        foreach (var role in Enum.GetValues<PartnerRole>())
        {
            foreach (var name in content.PartnersOf(role))
            {
                shown.Add((Key(name), role));
                var fromDatabase = affaire?.Partners.Any(p => p.Role == role && Key(p.Name) == Key(name)) == true;
                choices.Add(new PartnerChoice(name, role, Selected: true, fromDatabase));
            }
        }

        choices.AddRange((affaire?.Partners ?? [])
            .Where(partner => partner.AllowedOnWebsite && !shown.Contains((Key(partner.Name), partner.Role)))
            .Select(partner => new PartnerChoice(partner.Name, partner.Role, Selected: false, FromDatabase: true)));
        return choices;
    }

    private static string Key(string name) => name.Trim().ToUpperInvariant();
}
