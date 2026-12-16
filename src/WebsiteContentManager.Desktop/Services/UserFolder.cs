namespace WebsiteContentManager.Desktop.Services;

/// <summary>Dossier des réglages propres à l'utilisateur et au poste.</summary>
internal static class UserFolder
{
    public static string Path { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Ouest Structures", "WebsiteContentManager");
}
