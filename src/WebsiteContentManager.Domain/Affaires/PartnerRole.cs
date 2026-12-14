namespace WebsiteContentManager.Domain.Affaires;

/// <summary>
/// Rôle d'un partenaire sur le site. Les activités de la base
/// (table activites) sont rangées dans les trois listes du site.
/// </summary>
public enum PartnerRole
{
    Architect,
    Owner,
    Contractor,
}

public static class PartnerRoles
{
    private const int ArchitectActivity = 1;
    private const int ContractorActivity = 2;
    private const int OwnerActivity = 3;

    /// <summary>
    /// Activité de la base → liste du site. Les autres activités (bureaux
    /// d'études, etc.) n'ont pas de liste propre sur le site : elles sont
    /// affichées avec les entreprises.
    /// </summary>
    public static PartnerRole FromActivity(int activityId) => activityId switch
    {
        ArchitectActivity => PartnerRole.Architect,
        OwnerActivity => PartnerRole.Owner,
        ContractorActivity => PartnerRole.Contractor,
        _ => PartnerRole.Contractor,
    };

    public static string Label(this PartnerRole role) => role switch
    {
        PartnerRole.Architect => "Architectes",
        PartnerRole.Owner => "Maîtres d'ouvrage",
        PartnerRole.Contractor => "Entreprises",
        _ => role.ToString(),
    };
}
