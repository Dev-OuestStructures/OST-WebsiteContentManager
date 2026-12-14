namespace WebsiteContentManager.Infrastructure.Database;

/// <summary>Ligne brute d'une exécution ou d'une conception.</summary>
internal sealed record AffaireRow(
    string Kind,
    int Id,
    int Number,
    int? Year,
    DateTime? CreatedAt,
    string? Name,
    string? City,
    string? Geolocation,
    long Cost,
    double InvoicedRatio,
    string? OtherPartners,
    int? Architect,
    int? Architect2,
    int? Owner,
    int? Owner2,
    int? Contractor,
    int? Contractor2);

/// <summary>Ligne brute d'une société.</summary>
internal sealed record SocieteRow(int Id, string Name, string? FormerName, int ActivityId, bool AllowedOnWebsite, string? ActivityLabel);

/// <summary>Exécution (ID_affaire) liée à une conception (ID_cible).</summary>
internal sealed record LinkRow(int ExecutionId, int ConceptionId);

/// <summary>Ligne brute de contenus_divers.</summary>
internal sealed record WebContentRow(string Tags, string? Json);
