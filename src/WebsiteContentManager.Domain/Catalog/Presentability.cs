namespace WebsiteContentManager.Domain.Catalog;

/// <summary>Éléments qui comptent pour la présentation d'un projet.</summary>
public sealed record PresentabilityFacts(bool HasTitle, int ImageCount, bool HasDescription, int PartnerCount, bool HasLocation);

/// <summary>
/// Note de présentation : même règle que la colonne « Présentabilité »
/// d'OST-Gestion (LigneAffaire.CalculatePresentability), et liste de ce qui
/// manque pour progresser.
/// </summary>
public static class Presentability
{
    public static PresentabilityLevel Evaluate(PresentabilityFacts facts)
    {
        if (!facts.HasTitle)
        {
            return PresentabilityLevel.Nulle;
        }

        if (facts.ImageCount == 0)
        {
            return PresentabilityLevel.Mauvaise;
        }

        if (!facts.HasDescription || facts.PartnerCount == 0)
        {
            return PresentabilityLevel.Moyenne;
        }

        return facts.ImageCount > 1 ? PresentabilityLevel.Excellente : PresentabilityLevel.Bonne;
    }

    /// <summary>Conseils affichés à l'utilisateur, du plus important au moins important.</summary>
    public static IReadOnlyList<string> MissingItems(PresentabilityFacts facts)
    {
        var missing = new List<string>();
        if (!facts.HasTitle)
        {
            missing.Add("Donner un titre au projet");
        }

        if (facts.ImageCount == 0)
        {
            missing.Add("Ajouter au moins une image");
        }
        else if (facts.ImageCount == 1)
        {
            missing.Add("Ajouter d'autres images (2 minimum pour « Excellente »)");
        }

        if (!facts.HasDescription)
        {
            missing.Add("Rédiger le texte descriptif");
        }

        if (facts.PartnerCount == 0)
        {
            missing.Add("Choisir les partenaires à afficher");
        }

        if (!facts.HasLocation)
        {
            missing.Add("Renseigner la géolocalisation (carte du site)");
        }

        return missing;
    }

    public static string Label(this PresentabilityLevel level) => level switch
    {
        PresentabilityLevel.Nulle => "Nulle",
        PresentabilityLevel.Mauvaise => "Mauvaise",
        PresentabilityLevel.Moyenne => "Moyenne",
        PresentabilityLevel.Bonne => "Bonne",
        PresentabilityLevel.Excellente => "Excellente",
        _ => level.ToString(),
    };
}
