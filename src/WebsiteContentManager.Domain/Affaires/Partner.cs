namespace WebsiteContentManager.Domain.Affaires;

/// <summary>
/// Société intervenant sur une affaire (table societes).
/// </summary>
/// <param name="IsMain">Partenaire principal (architecte, maître d'ouvrage,
/// gros œuvre) ; sinon trouvé dans « Autres intervenants ».</param>
/// <param name="AllowedOnWebsite">Accord de la société pour apparaître sur le
/// site (colonne Web_Afficher) : sans accord, elle n'est jamais publiée.</param>
public sealed record Partner(int Id, string Name, PartnerRole Role, string ActivityLabel, bool IsMain, bool AllowedOnWebsite);
