using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Application.Editing;

/// <summary>Contrôles avant publication, avec des messages compréhensibles par tous.</summary>
public static class DraftValidator
{
    public static IReadOnlyList<string> Validate(ProjectDraft draft, bool hasCurrentCover)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(draft.Title))
        {
            errors.Add("Le titre est obligatoire.");
        }

        CheckLength(errors, draft.Title, ProjectLimits.Title, "Le titre");
        CheckLength(errors, draft.Mission, ProjectLimits.Mission, "La mission");
        CheckLength(errors, draft.Cost, ProjectLimits.Cost, "Le coût");
        CheckLength(errors, draft.Description, ProjectLimits.Description, "Le texte descriptif");

        if (draft.Year is < ProjectLimits.MinYear or > ProjectLimits.MaxYear)
        {
            errors.Add($"L'année doit être comprise entre {ProjectLimits.MinYear} et {ProjectLimits.MaxYear}.");
        }

        if (draft.Cover is null && !hasCurrentCover)
        {
            errors.Add("Choisissez l'image principale (étoile sur une photo).");
        }

        if (draft.Gallery.Count > ProjectLimits.Gallery)
        {
            errors.Add($"{ProjectLimits.Gallery} photos au maximum dans la galerie.");
        }

        foreach (var role in Enum.GetValues<PartnerRole>())
        {
            if (draft.SelectedPartners(role).Count() > ProjectLimits.NamesPerRole)
            {
                errors.Add($"{role.Label()} : {ProjectLimits.NamesPerRole} noms au maximum.");
            }
        }

        return errors;
    }

    private static void CheckLength(List<string> errors, string value, int max, string label)
    {
        if (value.Trim().Length > max)
        {
            errors.Add($"{label} dépasse {max} caractères.");
        }
    }
}
