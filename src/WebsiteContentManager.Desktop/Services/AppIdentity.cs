using System.Reflection;

namespace WebsiteContentManager.Desktop.Services;

/// <summary>Nom, signification, rôle et version de l'application, affichés à plusieurs endroits.</summary>
public static class AppIdentity
{
    public const string Name = "JASP";

    public const string Meaning = "JSON Administrator for Sites & Publishing";

    /// <summary>Ce que fait l'application, en clair.</summary>
    public const string Purpose = "Éditeur de contenu du site web";

    /// <summary>Titre de la fenêtre : le nom et ce que fait l'application.</summary>
    public const string Title = Name + " · " + Purpose;

    /// <summary>Le nom et sa signification (info-bulle du logo).</summary>
    public const string NameAndMeaning = Name + " · " + Meaning;

    /// <summary>Nom et numéro de version, identique à celui du programme d'installation.</summary>
    public static string NameAndVersion { get; } = $"{Name} {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}";
}
