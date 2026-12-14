namespace WebsiteContentManager.Infrastructure.Database;

/// <summary>Section « Database » de la configuration.</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Chaîne de connexion MySQL de la base de gestion (secret : appsettings.Local.json).</summary>
    public string ConnectionString { get; set; } = string.Empty;
}
