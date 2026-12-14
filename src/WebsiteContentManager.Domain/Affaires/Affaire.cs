namespace WebsiteContentManager.Domain.Affaires;

/// <summary>
/// Affaire de la base de gestion (exécution ou conception), en lecture seule :
/// seules les données utiles au site sont chargées.
/// </summary>
public sealed record Affaire
{
    /// <summary>Facturation sous ce seuil : chantier « en cours » sur le site (règle d'OST-Gestion).</summary>
    private const double WorkInProgressThreshold = 0.90;

    public required AffaireCode Code { get; init; }
    public required AffaireKind Kind { get; init; }
    public required int DatabaseId { get; init; }
    public required string Name { get; init; }
    public string? City { get; init; }
    public required int Year { get; init; }
    public GeoPoint? Location { get; init; }
    /// <summary>Coût de l'opération en € HT (0 : non renseigné).</summary>
    public long Cost { get; init; }
    /// <summary>Avancement de la facturation, de 0 à 1.</summary>
    public double InvoicedRatio { get; init; }
    /// <summary>Affaire liée (conception ↔ exécution) : mission « APD/PRO + EXE ».</summary>
    public bool HasLinkedAffaire { get; init; }
    public IReadOnlyList<Partner> Partners { get; init; } = [];
    public LegacyWebContent? LegacyContent { get; init; }

    public bool IsWorkInProgress => InvoicedRatio < WorkInProgressThreshold;

    /// <summary>« 21-487 - Collège Public - MELESSE » : libellé interne, comme dans OST-Gestion.</summary>
    public string DisplayName =>
        string.IsNullOrWhiteSpace(City) ? $"{Code} - {Name}" : $"{Code} - {Name} - {CityWithoutDistrict.ToUpperInvariant()}";

    /// <summary>« RENNES 3E » → « RENNES » ; « PARIS 75 » → « PARIS ».</summary>
    public string CityWithoutDistrict =>
        string.Join(' ', (City ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .TakeWhile(word => !char.IsDigit(word[0]) && !word.StartsWith('(')));

    /// <summary>Mission par défaut (règle du formulaire web d'OST-Gestion).</summary>
    public string DefaultMission => (Kind, HasLinkedAffaire) switch
    {
        (_, true) => "APD/PRO + EXE",
        (AffaireKind.Execution, false) => "EXE",
        _ => "APD/PRO",
    };

    /// <summary>Titre proposé pour le site : « Collège Public MELESSE ».</summary>
    public string SuggestedWebTitle =>
        LegacyContent?.HasTitle == true
            ? LegacyContent.Title!.Trim()
            : $"{Name.Trim()} {CityWithoutDistrict.ToUpperInvariant()}".Trim();
}
