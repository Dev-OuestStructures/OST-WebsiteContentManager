using System.Text.Json;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;

namespace WebsiteContentManager.Desktop.Services;

/// <summary>
/// Affichage clair ou sombre, propre à chaque poste. Le choix est gardé d'une
/// ouverture à l'autre ; sans choix, ou s'il est illisible, l'affichage est clair.
/// </summary>
public sealed partial class Appearance : ObservableObject
{
    private readonly string file;

    [ObservableProperty]
    private bool isDark;

    /// <param name="file">Fichier du réglage (dossier de données de l'utilisateur).</param>
    public Appearance(string file)
    {
        this.file = file;
        isDark = Read();
        Apply();
    }

    public static string DefaultFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Ouest Structures", "WebsiteContentManager", "affichage.json");

    partial void OnIsDarkChanged(bool value)
    {
        Apply();
        Save();
    }

    private void Apply()
    {
        if (Avalonia.Application.Current is { } application)
        {
            application.RequestedThemeVariant = IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
        }
    }

    private bool Read()
    {
        try
        {
            return File.Exists(file) && JsonSerializer.Deserialize<Settings>(File.ReadAllText(file))?.Dark == true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, JsonSerializer.Serialize(new Settings(IsDark)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Réglage de confort : l'affichage choisi vaut au moins jusqu'à la fermeture.
        }
    }

    private sealed record Settings(bool Dark);
}
