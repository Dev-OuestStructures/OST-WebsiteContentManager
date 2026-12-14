namespace WebsiteContentManager.Infrastructure.Images;

/// <summary>Section « Photos » de la configuration.</summary>
public sealed class PhotoOptions
{
    public const string SectionName = "Photos";

    /// <summary>
    /// Racine des affaires sur le NAS (variable NAS_AffairesRoot d'OST-Gestion,
    /// lecteur X:\ par défaut).
    /// </summary>
    public string AffairesRoot { get; set; } = Environment.GetEnvironmentVariable("NAS_AffairesRoot") ?? @"X:\";

    /// <summary>Garde-fou : nombre maximal de photos listées par affaire.</summary>
    public int MaxPhotos { get; set; } = 1500;
}
