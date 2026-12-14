namespace WebsiteContentManager.Domain.Website;

/// <summary>
/// Image déjà en ligne : référence stockée par le site (« /uploads/projects/… »
/// ou média du site historique) et adresse pour l'afficher.
/// </summary>
public sealed record ImageRef(string Ref, string Url);
