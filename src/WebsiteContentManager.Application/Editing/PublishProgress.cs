namespace WebsiteContentManager.Application.Editing;

/// <summary>Étape de publication affichée à l'utilisateur.</summary>
/// <param name="Percent">De 0 à 100.</param>
public sealed record PublishProgress(string Step, int Percent)
{
    /// <summary>Images prêtes : le contenu est envoyé au site, qui doit encore répondre.</summary>
    public static PublishProgress SavingOnWebsite { get; } = new("Enregistrement sur le site", 95);

    public static PublishProgress Done { get; } = new("Publié", 100);

    /// <summary>Avancement d'une série (photos traitées une à une), réparti entre deux pourcentages.</summary>
    /// <param name="done">Éléments déjà traités, sur <paramref name="total"/>.</param>
    public static PublishProgress Between(string step, int done, int total, int fromPercent, int toPercent) =>
        new(step, fromPercent + ((toPercent - fromPercent) * done / Math.Max(1, total)));
}
