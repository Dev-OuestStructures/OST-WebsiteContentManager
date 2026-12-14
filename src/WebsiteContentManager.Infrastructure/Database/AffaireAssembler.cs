using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Infrastructure.Database;

/// <summary>
/// Assemble les affaires à partir des lignes brutes, en mémoire (aucune
/// requête par affaire : c'était la principale lenteur d'OST-Gestion).
/// </summary>
internal sealed class AffaireAssembler
{
    private readonly Dictionary<int, SocieteRow> societesById;
    private readonly Dictionary<string, SocieteRow> societesByName;
    private readonly HashSet<int> linkedExecutions;
    private readonly HashSet<int> linkedConceptions;
    private readonly Dictionary<(AffaireKind, int), LegacyWebContent> legacyContents;

    public AffaireAssembler(
        IEnumerable<SocieteRow> societes,
        IEnumerable<LinkRow> links,
        IEnumerable<WebContentRow> webContents)
    {
        var societeList = societes.ToList();
        societesById = societeList.ToDictionary(s => s.Id);
        societesByName = new Dictionary<string, SocieteRow>(StringComparer.OrdinalIgnoreCase);
        foreach (var societe in societeList)
        {
            // Nom actuel prioritaire sur l'ancien nom d'une autre société.
            societesByName.TryAdd(societe.Name.Trim(), societe);
        }

        foreach (var societe in societeList.Where(s => !string.IsNullOrWhiteSpace(s.FormerName)))
        {
            societesByName.TryAdd(societe.FormerName!.Trim(), societe);
        }

        var linkList = links.ToList();
        linkedExecutions = linkList.Select(link => link.ExecutionId).ToHashSet();
        linkedConceptions = linkList.Select(link => link.ConceptionId).ToHashSet();
        legacyContents = ParseLegacyContents(webContents);
    }

    public IReadOnlyList<Affaire> Assemble(IEnumerable<AffaireRow> rows) =>
        rows.Select(TryAssemble).OfType<Affaire>().ToList();

    private Affaire? TryAssemble(AffaireRow row)
    {
        var kind = row.Kind == "execution" ? AffaireKind.Execution : AffaireKind.Conception;
        var year = row.Year is > 1900 ? row.Year.Value : row.CreatedAt?.Year ?? 0;
        if (year == 0 || row.Number <= 0)
        {
            return null; // Affaire incomplète : impossible de la numéroter.
        }

        var code = kind == AffaireKind.Execution
            ? AffaireCode.ForExecution(year, row.Number)
            : AffaireCode.ForConception(row.Number);
        return new Affaire
        {
            Code = code,
            Kind = kind,
            DatabaseId = row.Id,
            Name = row.Name?.Trim() ?? string.Empty,
            City = row.City?.Trim(),
            Year = year,
            Location = GeoPoint.TryParse(row.Geolocation),
            Cost = row.Cost,
            InvoicedRatio = row.InvoicedRatio,
            HasLinkedAffaire = kind == AffaireKind.Execution
                ? linkedExecutions.Contains(row.Id)
                : linkedConceptions.Contains(row.Id),
            Partners = PartnersOf(row),
            LegacyContent = legacyContents.GetValueOrDefault((kind, row.Id)),
        };
    }

    /// <summary>Partenaires principaux (colonnes de l'affaire), puis « Autres intervenants » retrouvés par leur nom.</summary>
    private List<Partner> PartnersOf(AffaireRow row)
    {
        var partners = new List<Partner>();
        var seen = new HashSet<int>();

        void AddMain(int? id, PartnerRole role)
        {
            if (id is { } societeId && societesById.TryGetValue(societeId, out var societe) && seen.Add(societeId))
            {
                partners.Add(ToPartner(societe, role, isMain: true));
            }
        }

        AddMain(row.Contractor, PartnerRole.Contractor);
        AddMain(row.Contractor2, PartnerRole.Contractor);
        AddMain(row.Owner, PartnerRole.Owner);
        AddMain(row.Owner2, PartnerRole.Owner);
        AddMain(row.Architect, PartnerRole.Architect);
        AddMain(row.Architect2, PartnerRole.Architect);

        foreach (var name in (row.OtherPartners ?? string.Empty).Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (societesByName.TryGetValue(name, out var societe) && seen.Add(societe.Id))
            {
                partners.Add(ToPartner(societe, PartnerRoles.FromActivity(societe.ActivityId), isMain: false));
            }
        }

        return partners;
    }

    private static Partner ToPartner(SocieteRow societe, PartnerRole role, bool isMain) =>
        new(societe.Id, societe.Name.Trim(), role, societe.ActivityLabel ?? role.Label(), isMain, societe.AllowedOnWebsite);

    private static Dictionary<(AffaireKind, int), LegacyWebContent> ParseLegacyContents(IEnumerable<WebContentRow> rows)
    {
        var contents = new Dictionary<(AffaireKind, int), LegacyWebContent>();
        foreach (var row in rows)
        {
            if (LegacyWebContentParser.ParseTags(row.Tags) is { } key
                && LegacyWebContentParser.ParseContent(row.Json) is { } content)
            {
                contents[key] = content;
            }
        }

        return contents;
    }
}
