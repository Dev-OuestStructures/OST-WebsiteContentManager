namespace WebsiteContentManager.Domain.Affaires;

/// <summary>
/// Contenu web saisi dans OST-Gestion (table contenus_divers), en lecture
/// seule : il sert de point de départ quand une affaire est publiée pour la
/// première fois sur le nouveau site, et au rapprochement des projets.
/// </summary>
public sealed record LegacyWebContent(
    string? Title,
    string? Description,
    string? Mission,
    bool Displayed,
    bool Featured,
    IReadOnlySet<int> VisiblePartnerIds)
{
    /// <summary>Titre par défaut d'OST-Gestion (jamais saisi).</summary>
    public const string UntitledPlaceholder = "[Sans titre]";

    public bool HasTitle =>
        !string.IsNullOrWhiteSpace(Title) && Title.Trim() != UntitledPlaceholder;
}
