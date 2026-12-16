using System.Reflection;

namespace WebsiteContentManager.Desktop.Services;

/// <summary>Nom, signification et version de l'application, affichés à plusieurs endroits.</summary>
public static class AppIdentity
{
    public const string Name = "JASP";

    public const string Meaning = "JSON Administrator for Sites & Publishing";

    public const string Title = Name + " · " + Meaning;

    /// <summary>Nom et numéro de version, identique à celui du programme d'installation.</summary>
    public static string NameAndVersion { get; } = $"{Name} {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}";
}
